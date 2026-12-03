using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quan ly nhiem vu: nhan, theo doi tien do, hoan thanh / that bai, trao thuong.
/// Giu xuyen Scene (giong GameSession / InventoryManager).
///
/// Cac he thong khac bao tien do bang:
///   QuestManager.Instance.Report(ObjectiveType.Talk, "ba");
/// Muc tieu Collect tu dem theo tui do, khong can bao.
/// </summary>
public class QuestManager : MonoBehaviour
{
    private static QuestManager instance;

    public static QuestManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<QuestManager>();
                if (instance == null)
                {
                    var obj = new GameObject("QuestManager");
                    if (!Application.isPlaying)
                        obj.hideFlags = HideFlags.HideAndDontSave;
                    instance = obj.AddComponent<QuestManager>();
                }
            }

            return instance;
        }
    }

    private readonly Dictionary<string, QuestProgress> quests = new Dictionary<string, QuestProgress>();
    private InventoryManager hookedInventory;

    public event Action<QuestProgress> OnQuestStarted;
    /// <summary>Tien do mot muc tieu thay doi.</summary>
    public event Action<QuestProgress> OnQuestUpdated;
    public event Action<QuestProgress> OnQuestCompleted;
    public event Action<QuestProgress> OnQuestFailed;
    /// <summary>Bat ky thay doi nao (dung cho Quest Tracker).</summary>
    public event Action OnChanged;

    /// <summary>Quest dang hien tren Quest Tracker.</summary>
    public QuestProgress Tracked { get; private set; }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (Application.isPlaying)
            DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (hookedInventory != null)
            hookedInventory.OnChanged -= HandleInventoryChanged;

        if (instance == this)
            instance = null;
    }

    // ------------------------------------------------------------------ tra cuu

    public QuestProgress Get(string id)
    {
        return id != null && quests.TryGetValue(id, out var p) ? p : null;
    }

    public QuestState GetState(string id)
    {
        var p = Get(id);
        return p != null ? p.State : QuestState.NotStarted;
    }

    public bool IsActive(string id) => GetState(id) == QuestState.Active;
    public bool IsCompleted(string id) => GetState(id) == QuestState.Completed;

    public List<QuestProgress> GetQuests(QuestState state)
    {
        var result = new List<QuestProgress>();
        foreach (var p in quests.Values)
        {
            if (p.State == state)
                result.Add(p);
        }

        return result;
    }

    // ------------------------------------------------------------------ nhan nhiem vu

    public bool StartQuest(string id)
    {
        return StartQuest(QuestDatabase.Get(id));
    }

    /// <summary>Nhan nhiem vu. Khong nhan lai quest dang lam hoac da xong (quest that bai thi nhan lai duoc).</summary>
    public bool StartQuest(QuestData quest)
    {
        if (quest == null || string.IsNullOrEmpty(quest.id))
            return false;

        var state = GetState(quest.id);
        if (state == QuestState.Active || state == QuestState.Completed)
            return false;

        HookInventory();

        var p = new QuestProgress(quest);
        quests[quest.id] = p;
        Tracked = p;

        OnQuestStarted?.Invoke(p);

        foreach (var item in quest.itemsOnStart)
            InventoryManager.Instance.Add(item.itemId, item.amount);

        Evaluate(p);
        OnChanged?.Invoke();
        return true;
    }

    public void Track(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active)
            return;

        Tracked = p;
        OnChanged?.Invoke();
    }

    // ------------------------------------------------------------------ bao tien do

    /// <summary>
    /// Bao mot hanh dong cua Player. Moi quest dang lam co muc tieu dang mo cung loai va cung targetId
    /// se duoc cong tien do. targetId khong phan biet hoa thuong.
    /// </summary>
    /// <returns>true neu co it nhat mot muc tieu duoc cong tien do.</returns>
    public bool Report(ObjectiveType type, string targetId, int amount = 1)
    {
        if (type == ObjectiveType.Collect || string.IsNullOrEmpty(targetId) || amount <= 0)
            return false;

        bool any = false;

        foreach (var p in GetQuests(QuestState.Active))
        {
            bool changed = false;

            for (int i = 0; i < p.ObjectiveCount; i++)
            {
                var objective = p.Quest.objectives[i];
                if (!p.IsObjectiveOpen(i) || objective.type != type ||
                    !string.Equals(objective.targetId, targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                p.progress[i] = Mathf.Min(objective.amount, p.progress[i] + amount);
                changed = true;
            }

            if (changed)
            {
                any = true;
                Evaluate(p);
            }
        }

        return any;
    }

    /// <summary>Xong ngay muc tieu dang lam cua quest (dung de test / cutscene).</summary>
    public void ForceCompleteCurrentObjective(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active)
            return;

        for (int i = 0; i < p.ObjectiveCount; i++)
        {
            if (!p.IsObjectiveOpen(i))
                continue;

            var objective = p.Quest.objectives[i];
            if (objective.type == ObjectiveType.Collect)
            {
                int missing = objective.amount - InventoryManager.Instance.Count(objective.targetId);
                if (missing > 0)
                    InventoryManager.Instance.Add(objective.targetId, missing);
            }

            p.progress[i] = objective.amount;
            break;
        }

        Evaluate(p);
    }

    private void HookInventory()
    {
        var inventory = InventoryManager.Instance;
        if (hookedInventory == inventory)
            return;

        if (hookedInventory != null)
            hookedInventory.OnChanged -= HandleInventoryChanged;

        hookedInventory = inventory;
        hookedInventory.OnChanged += HandleInventoryChanged;
    }

    private void HandleInventoryChanged()
    {
        foreach (var p in GetQuests(QuestState.Active))
            Evaluate(p);
    }

    /// <summary>Cap nhat muc tieu Collect, chuyen sang muc tieu ke, hoan thanh neu xong het.</summary>
    private void Evaluate(QuestProgress p)
    {
        if (p.State != QuestState.Active)
            return;

        var inventory = InventoryManager.Instance;
        bool changed = false;

        // Quest lan luot co the qua nhieu muc tieu mot luc (vd: da co san vat pham)
        while (true)
        {
            for (int i = 0; i < p.ObjectiveCount; i++)
            {
                var objective = p.Quest.objectives[i];
                if (objective.type != ObjectiveType.Collect)
                    continue;

                // Quest lan luot: muc tieu da qua thi giu nguyen, muc tieu chua toi thi chua dem
                if (p.Quest.sequential && i != p.CurrentIndex)
                    continue;

                int count = Mathf.Min(objective.amount, inventory.Count(objective.targetId));
                if (count != p.progress[i])
                {
                    p.progress[i] = count;
                    changed = true;
                }
            }

            if (p.Quest.sequential && p.CurrentIndex < p.ObjectiveCount && p.IsObjectiveDone(p.CurrentIndex))
            {
                p.CurrentIndex++;
                changed = true;
                continue;
            }

            break;
        }

        if (p.AllObjectivesDone)
        {
            Complete(p);
            return;
        }

        if (changed)
        {
            OnQuestUpdated?.Invoke(p);
            OnChanged?.Invoke();
        }
    }

    // ------------------------------------------------------------------ hoan thanh / that bai

    public bool CompleteQuest(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active)
            return false;

        Complete(p);
        return true;
    }

    private void Complete(QuestProgress p)
    {
        // Doi trang thai truoc de cac thay doi tui do ben duoi khong danh gia lai quest nay
        p.State = QuestState.Completed;
        var quest = p.Quest;
        var inventory = InventoryManager.Instance;

        foreach (var objective in quest.objectives)
        {
            if (objective.type == ObjectiveType.Collect && objective.consumeItems)
                inventory.Remove(objective.targetId, Mathf.Min(objective.amount, inventory.Count(objective.targetId)));
        }

        if (quest.coinReward > 0)
            GameSession.Instance.AddCoins(quest.coinReward);

        foreach (var reward in quest.itemRewards)
            inventory.Add(reward.itemId, reward.amount);

        if (Tracked == p)
            Tracked = FirstActive();

        OnQuestCompleted?.Invoke(p);
        OnChanged?.Invoke();

        if (!string.IsNullOrEmpty(quest.nextQuestId))
            StartQuest(quest.nextQuestId);
    }

    /// <summary>Danh dau that bai (vd: noi banh bi chuot pha, het thoi gian).</summary>
    public bool FailQuest(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active)
            return false;

        p.State = QuestState.Failed;

        if (Tracked == p)
            Tracked = FirstActive();

        OnQuestFailed?.Invoke(p);
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Xoa toan bo tien do (vd: New Game).</summary>
    public void ResetAll()
    {
        quests.Clear();
        Tracked = null;
        OnChanged?.Invoke();
    }

    private QuestProgress FirstActive()
    {
        foreach (var p in quests.Values)
        {
            if (p.State == QuestState.Active)
                return p;
        }

        return null;
    }
}
