using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Du lieu nhiem vu ghi ra file (chi luu id, trang thai va tien do).</summary>
[Serializable]
public class QuestSaveData
{
    public int version = 1;
    public string trackedId;
    public List<SavedQuest> quests = new List<SavedQuest>();
}

[Serializable]
public class SavedQuest
{
    public string id;
    public int objectiveSchemaVersion;
    public QuestState state;
    public int currentIndex;
    public int[] progress;
    public List<string> completedTargets;
}

/// <summary>
/// Quan ly nhiem vu: nhan, theo doi tien do, hoan thanh / that bai, trao thuong.
/// Giu xuyen Scene (giong GameSession / InventoryManager).
///
/// Cac he thong khac bao tien do bang:
///   QuestManager.Instance.Report(ObjectiveType.Talk, "ba");
/// Muc tieu Collect tu dem theo tui do, khong can bao.
/// Tu nap tien do da luu khi game chay, tu luu moi khi co thay doi va khi thoat game.
/// </summary>
public partial class QuestManager : MonoBehaviour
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

    public const string SaveKey = "quests";

    [Tooltip("Tu luu khi tien do thay doi va khi thoat game")]
    [SerializeField] private bool autoSave = true;

    private readonly Dictionary<string, QuestProgress> quests = new Dictionary<string, QuestProgress>();
    private InventoryManager hookedInventory;
    private bool dirty;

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

        if (!Application.isPlaying)
            return;

        DontDestroyOnLoad(gameObject);

        if (autoSave)
        {
            LoadFromDisk();
            OnChanged += MarkDirty;
        }
    }

    private void Start()
    {
        // Doi chieu muc tieu Collect voi tui do vua nap
        if (Application.isPlaying)
            HandleInventoryChanged();
    }

    private void OnDestroy()
    {
        OnChanged -= MarkDirty;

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

    /// <summary>
    /// Nhan moi quest autoStart da du dieu kien (requiredQuestId da xong).
    /// Goi khi Player vao map choi va sau moi lan hoan thanh quest.
    /// </summary>
    public int StartAvailableQuests()
    {
        var previousTracked = Tracked;
        QuestProgress firstStarted = null;
        int started = 0;

        foreach (var quest in QuestDatabase.AllInOrder())
        {
            if (!quest.autoStart || GetState(quest.id) != QuestState.NotStarted)
                continue;

            if (!string.IsNullOrEmpty(quest.requiredQuestId) && !IsCompleted(quest.requiredQuestId))
                continue;

            // Viec cua ngay sau chi mo khi sang ngay do (DayNightManager goi lai luc sang ngay moi)
            if (quest.availableFromDay > 0 && DayNightManager.Instance.Day < quest.availableFromDay)
                continue;

            if (StartQuest(quest))
            {
                started++;
                firstStarted ??= Get(quest.id);
            }
        }

        // Nhan nhieu quest mot luc: van theo doi quest cu, chua co thi theo doi quest dau tien
        if (started > 0)
        {
            Tracked = previousTracked != null && previousTracked.State == QuestState.Active
                ? previousTracked
                : firstStarted != null && firstStarted.State == QuestState.Active ? firstStarted : FirstActive();
            OnChanged?.Invoke();
        }

        return started;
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
            // Recipient objectives can only advance through the inventory/save transaction.
            if ((p.Quest.id == LuckyMoneyQuestId || p.Quest.id == FlowerQuestId || p.Quest.id == HouseCleaningQuestId) && type == ObjectiveType.Custom)
                continue;
            // Recheck ingredients before accepting the final NPC interaction.
            if (p.Quest.requiresTurnIn)
                Evaluate(p);
            if (p.State != QuestState.Active)
                continue;
            bool changed = false;

            for (int i = 0; i < p.ObjectiveCount; i++)
            {
                var objective = p.Quest.objectives[i];
                if (!p.IsObjectiveOpen(i) || objective.type != type ||
                    !string.Equals(objective.targetId, targetId, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (p.Quest.requiresTurnIn && i == p.ObjectiveCount - 1 &&
                    !string.IsNullOrEmpty(p.Quest.turnInScene) &&
                    SceneManager.GetActiveScene().name != p.Quest.turnInScene)
                    continue;

                p.progress[i] = Mathf.Min(objective.amount, p.progress[i] + amount);
                changed = true;
            }

            if (changed)
            {
                any |= Evaluate(p, true);
            }
        }

        return any;
    }

    /// <summary>Synchronize a reversible custom objective with a world count.</summary>
    public bool SetCustomObjectiveProgress(string questId, string targetId, int amount)
    {
        if (questId == FlowerQuestId || questId == HouseCleaningQuestId) return false;
        var quest = Get(questId);
        if (quest == null || quest.State != QuestState.Active || string.IsNullOrEmpty(targetId))
            return false;

        for (int i = 0; i < quest.ObjectiveCount; i++)
        {
            var objective = quest.Quest.objectives[i];
            if (objective.type != ObjectiveType.Custom ||
                !string.Equals(objective.targetId, targetId, StringComparison.OrdinalIgnoreCase))
                continue;

            int value = Mathf.Clamp(amount, 0, objective.amount);
            if (quest.progress[i] == value)
                return true;
            quest.progress[i] = value;
            Evaluate(quest, true);
            SaveToDisk();
            return true;
        }
        return false;
    }

    /// <summary>Xong ngay muc tieu dang lam cua quest (dung de test / cutscene).</summary>
    public void ForceCompleteCurrentObjective(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active || p.Quest.requiresTurnIn || id == FlowerQuestId || id == HouseCleaningQuestId)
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

        Evaluate(p, true);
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

    /// <summary>
    /// Cap nhat muc tieu Collect, chuyen sang muc tieu ke, hoan thanh neu xong het.
    /// progressChanged = vua cong tien do tu ben ngoai (Report), luon bao cho UI.
    /// </summary>
    private bool Evaluate(QuestProgress p, bool progressChanged = false)
    {
        if (p.State != QuestState.Active)
            return false;

        var inventory = InventoryManager.Instance;
        bool changed = progressChanged;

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
            if (Complete(p)) return true;
            // A rejected turn-in (full bag / save failure) remains available to retry.
            if (p.Quest.requiresTurnIn && p.ObjectiveCount > 0)
            {
                p.progress[p.ObjectiveCount - 1] = 0;
                p.CurrentIndex = Mathf.Min(p.CurrentIndex, p.ObjectiveCount - 1);
            }
            OnQuestUpdated?.Invoke(p);
            OnChanged?.Invoke();
            return false;
        }

        if (changed)
        {
            OnQuestUpdated?.Invoke(p);
            OnChanged?.Invoke();
        }
        return true;
    }

    // ------------------------------------------------------------------ hoan thanh / that bai

    public bool CompleteQuest(string id)
    {
        var p = Get(id);
        if (p == null || p.State != QuestState.Active || p.Quest.requiresTurnIn || id == FlowerQuestId || id == HouseCleaningQuestId)
            return false;

        return Complete(p);
    }

    private bool Complete(QuestProgress p)
    {
        if (p.State != QuestState.Active) return false;
        if (p.Quest.id == HouseCleaningQuestId)
        {
            if (!AllHouseSpotsDone(p) || !CommitTurnIn(p)) return false;
        }
        else if (p.Quest.requiresTurnIn)
        {
            if (!CommitTurnIn(p)) return false;
        }
        else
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
        }

        FinishCompletion(p);
        return true;
    }

    private void FinishCompletion(QuestProgress p)
    {
        if (Tracked == p)
            Tracked = FirstActive();

        OnQuestCompleted?.Invoke(p);
        OnChanged?.Invoke();

        if (!string.IsNullOrEmpty(p.Quest.nextQuestId))
            StartQuest(p.Quest.nextQuestId);

        StartAvailableQuests();
    }

    private bool CommitTurnIn(QuestProgress p, Func<SaveFileWrite[], bool> persist = null)
    {
        persist ??= SaveSystem.SaveBatch;
        if (!p.AllObjectivesDone || (!string.IsNullOrEmpty(p.Quest.turnInScene) &&
            SceneManager.GetActiveScene().name != p.Quest.turnInScene)) return false;

        var costs = new List<ItemReward>();
        foreach (var objective in p.Quest.objectives)
            if (objective.type == ObjectiveType.Collect && objective.consumeItems)
                costs.Add(new ItemReward { itemId = objective.targetId, amount = objective.amount });

        var trust = VillageTrustManager.Instance;
        trust.HookQuests();
        var trustData = trust.CreateQuestRewardSaveData(p.Quest);
        var session = GameSession.Instance;
        return InventoryManager.Instance.ExchangeAndPersist(costs, p.Quest.itemRewards, inventoryData =>
        {
            var questData = CreateSaveData();
            questData.quests.Find(saved => saved.id == p.Quest.id).state = QuestState.Completed;
            if (questData.trackedId == p.Quest.id)
                questData.trackedId = questData.quests.Find(saved => saved.id != p.Quest.id && saved.state == QuestState.Active)?.id;
            var writes = new List<SaveFileWrite>
            {
                SaveFileWrite.Create(InventoryManager.SaveKey, inventoryData),
                SaveFileWrite.Create(SaveKey, questData),
                SaveFileWrite.Create(VillageTrustManager.SaveKey, trustData)
            };
            if (p.Quest.coinReward > 0)
                writes.Add(SaveFileWrite.Create(GameSession.SaveKey, new SessionSaveData
                {
                    version = 1,
                    health = session.Health <= 0 ? session.MaxHealth : session.Health,
                    stamina = session.Health <= 0 ? session.MaxStamina : session.Stamina,
                    coins = (int)Math.Min(int.MaxValue, (long)session.Coins + p.Quest.coinReward)
                }));
            // Reuse the existing World State journal: all rewards and completion commit together.
            return persist(writes.ToArray());
        }, () =>
        {
            p.State = QuestState.Completed;
            p.RewardsCommitted = true;
            if (p.Quest.coinReward > 0) session.AddCoins(p.Quest.coinReward);
            trust.ApplyCommittedQuestReward(p.Quest, trustData);
        });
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

    /// <summary>Xoa toan bo tien do trong bo nho (vd: New Game).</summary>
    public void ResetAll()
    {
        quests.Clear();
        Tracked = null;
        OnChanged?.Invoke();
    }

    // ------------------------------------------------------------------ luu / nap

    private void MarkDirty()
    {
        dirty = true;
    }

    // Gom moi thay doi trong mot frame thanh mot lan ghi file
    private void LateUpdate()
    {
        if (dirty)
            SaveToDisk();
    }

    private void OnApplicationQuit()
    {
        if (dirty)
            SaveToDisk();
    }

    public bool SaveToDisk()
    {
        bool saved = SaveSystem.Save(SaveKey, CreateSaveData());
        dirty = !saved;
        return saved;
    }

    public bool LoadFromDisk()
    {
        if (!SaveSystem.TryLoad(SaveKey, out QuestSaveData data))
            return false;

        LoadSaveData(data);
        dirty = false;
        return true;
    }

    /// <summary>Xoa tien do va file luu (dung cho New Game).</summary>
    public void DeleteSave()
    {
        ResetAll();
        SaveSystem.Delete(SaveKey);
        dirty = false; // khong ghi lai file rong vua xoa
    }

    /// <summary>
    /// Phien ban danh sach muc tieu cua quest (tang khi doi / them muc tieu de nap file luu cu cho dung).
    /// li_xi 1: doi nhat bao sang tang bao. cho_hoa 1: mua canh dao.
    /// noi_banh 1: them mua va so che; 2: them dat noi, nhom lua, vot banh.
    /// </summary>
    private static int ObjectiveSchemaVersion(string questId) =>
        questId == BanhChungPrepTracker.QuestId ? 2 :
        questId == LuckyMoneyQuestId || questId == FlowerQuestId ? 1 : 0;

    /// <summary>Thu tu targetId cua ban cu (null = khong can ghep lai).</summary>
    private static string[] OldObjectiveOrder(string questId, int savedVersion)
    {
        if (questId == BanhChungPrepTracker.QuestId && savedVersion == 0)
            return new[] { "la_dong_da_dat", "lat_tre", "chieu_da_nhat", "chieu_da_trai", "banh_da_goi" };
        if (questId == BanhChungPrepTracker.QuestId && savedVersion == 1)
            return new[] { "lat_tre", "mua_nguyen_lieu", "so_che_nguyen_lieu",
                "chieu_da_nhat", "chieu_da_trai", "la_dong_da_dat", "banh_da_goi" };
        return null;
    }

    public QuestSaveData CreateSaveData()
    {
        var data = new QuestSaveData { trackedId = Tracked?.Quest.id };

        foreach (var p in quests.Values)
        {
            data.quests.Add(new SavedQuest
            {
                id = p.Quest.id,
                objectiveSchemaVersion = ObjectiveSchemaVersion(p.Quest.id),
                state = p.State,
                currentIndex = p.CurrentIndex,
                progress = (int[])p.progress.Clone(),
                completedTargets = p.completedTargets.Count == 0 ? null : new List<string>(p.completedTargets)
            });
        }

        return data;
    }

    /// <summary>
    /// Thay toan bo tien do bang du lieu da luu. Khong phat banner "Nhiem vu moi".
    /// Quest khong con trong Resources/Quests thi bo qua; so muc tieu thay doi thi giu phan khop.
    /// </summary>
    public void LoadSaveData(QuestSaveData data)
    {
        quests.Clear();
        Tracked = null;

        if (data != null && data.quests != null)
        {
            foreach (var saved in data.quests)
            {
                var quest = saved != null ? QuestDatabase.Get(saved.id) : null;
                if (quest == null || saved.state == QuestState.NotStarted)
                    continue;

                var p = new QuestProgress(quest) { State = saved.state };
                var oldOrder = OldObjectiveOrder(quest.id, saved.objectiveSchemaVersion);
                if (oldOrder != null && saved.progress != null)
                {
                    // Muc tieu da doi thu tu / them moi: ghep tien do cu theo targetId, khong theo vi tri
                    for (int i = 0; i < p.ObjectiveCount; i++)
                    {
                        int old = Array.IndexOf(oldOrder, quest.objectives[i].targetId);
                        if (old >= 0 && old < saved.progress.Length)
                            p.progress[i] = Mathf.Clamp(saved.progress[old], 0, quest.objectives[i].amount);
                    }
                }
                else
                {
                    int count = Mathf.Min(p.ObjectiveCount, saved.progress != null ? saved.progress.Length : 0);
                    for (int i = 0; i < count; i++)
                        p.progress[i] = Mathf.Clamp(saved.progress[i], 0, quest.objectives[i].amount);
                }
                if (quest.id == BanhChungPrepTracker.QuestId &&
                    saved.objectiveSchemaVersion < 2 && saved.state == QuestState.Completed)
                {
                    // A finished legacy quest keeps its reward and reads as fully completed.
                    for (int i = 0; i < p.ObjectiveCount; i++)
                        p.progress[i] = quest.objectives[i].amount;
                }
                p.CurrentIndex = Mathf.Clamp(saved.currentIndex, 0, p.ObjectiveCount);
                if (quest.id == BanhChungPrepTracker.QuestId &&
                    saved.objectiveSchemaVersion < 2 && saved.state == QuestState.Completed)
                    p.CurrentIndex = p.ObjectiveCount;
                if (quest.id == HouseCleaningQuestId) RestoreHouseCleaningTargets(p, saved.completedTargets);
                // Old li_xi progress meant collecting an envelope, not giving one.
                // Preserve finished quests/rewards; never reinterpret old active progress as a gift.
                if (quest.id == LuckyMoneyQuestId && saved.objectiveSchemaVersion == 0)
                {
                    Array.Clear(p.progress, 0, p.progress.Length);
                    p.CurrentIndex = 0;
                }
                if (quest.id == FlowerQuestId && saved.objectiveSchemaVersion == 0 && p.ObjectiveCount > 0)
                {
                    // The old last objective counted ownership; it is not proof of a new purchase.
                    int purchaseIndex = p.ObjectiveCount - 1;
                    p.progress[purchaseIndex] = 0;
                    p.CurrentIndex = Mathf.Min(p.CurrentIndex, purchaseIndex);
                }
                quests[quest.id] = p;
            }

            var tracked = Get(data.trackedId);
            Tracked = tracked != null && tracked.State == QuestState.Active ? tracked : FirstActive();
        }

        if (FirstActive() != null)
            HookInventory();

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
