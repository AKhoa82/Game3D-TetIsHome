using System;
using System.Collections.Generic;
using UnityEngine;

public enum VillageTrustTier
{
    Low,
    Medium,
    High
}

[Serializable]
public class TrustChange
{
    public int delta;
    public string reason;
}

[Serializable]
public class VillageTrustSaveData
{
    public int version = 1;
    public int value;

    public List<TrustChange> history =
        new List<TrustChange>();

    public List<string> awarded =
        new List<string>();
}

public class VillageTrustManager : MonoBehaviour
{
    private static VillageTrustManager instance;

    public static VillageTrustManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance =
                    FindFirstObjectByType<VillageTrustManager>();

                if (instance == null)
                {
                    var obj =
                        new GameObject("VillageTrustManager");

                    if (!Application.isPlaying)
                        obj.hideFlags =
                            HideFlags.HideAndDontSave;

                    instance =
                        obj.AddComponent<VillageTrustManager>();
                }
            }

            return instance;
        }
    }

    public const string SaveKey = "trust";
    public const int MinValue = 0;
    public const int MaxValue = 100;

    [Header("Diem")]
    [Tooltip("Niem Tin luc bat dau van moi")]
    [SerializeField, Range(MinValue, MaxValue)]
    private int startValue = 50;

    [Tooltip("Tu muc nay tro len la Trung binh")]
    [SerializeField, Range(MinValue, MaxValue)]
    private int mediumThreshold = 50;

    [Tooltip("Tu muc nay tro len la Cao")]
    [SerializeField, Range(MinValue, MaxValue)]
    private int highThreshold = 80;

    [Header("Luu")]
    [SerializeField] private bool autoSave = true;
    [SerializeField, Min(1)] private int maxHistory = 50;

    private int value;

    private readonly List<TrustChange> history =
        new List<TrustChange>();

    private readonly HashSet<string> awarded =
        new HashSet<string>();

    private QuestManager hookedQuests;
    private bool loaded;

    public event Action<int, int, string> OnChanged;

    public int Value
    {
        get
        {
            EnsureLoaded();
            return value;
        }
    }

    public float Normalized =>
        Mathf.InverseLerp(MinValue, MaxValue, Value);

    public IReadOnlyList<TrustChange> History => history;

    public int MediumThreshold => mediumThreshold;
    public int HighThreshold => highThreshold;

    public VillageTrustTier Tier => TierOf(Value);

    public VillageTrustTier TierOf(int trust)
    {
        if (trust >= highThreshold)
            return VillageTrustTier.High;

        return trust >= mediumThreshold
            ? VillageTrustTier.Medium
            : VillageTrustTier.Low;
    }

    public static string TierLabel(VillageTrustTier tier)
    {
        switch (tier)
        {
            case VillageTrustTier.High:
                return "Gắn bó";

            case VillageTrustTier.Medium:
                return "Thân quen";

            default:
                return "Xa cách";
        }
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Instance.HookQuests();
    }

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

        EnsureLoaded();
    }

    private void Start()
    {
        HookQuests();
    }

    private void OnDestroy()
    {
        if (hookedQuests != null)
        {
            hookedQuests.OnQuestCompleted -=
                HandleQuestCompleted;

            hookedQuests.OnQuestFailed -=
                HandleQuestFailed;
        }

        if (instance == this)
            instance = null;
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        value = startValue;

        if (Application.isPlaying &&
            autoSave &&
            SaveSystem.TryLoad(
                SaveKey,
                out VillageTrustSaveData data))
        {
            LoadSaveData(data, false);
        }
    }

    public void HookQuests()
    {
        var quests = QuestManager.Instance;

        if (hookedQuests == quests)
            return;

        if (hookedQuests != null)
        {
            hookedQuests.OnQuestCompleted -=
                HandleQuestCompleted;

            hookedQuests.OnQuestFailed -=
                HandleQuestFailed;
        }

        hookedQuests = quests;

        hookedQuests.OnQuestCompleted +=
            HandleQuestCompleted;

        hookedQuests.OnQuestFailed +=
            HandleQuestFailed;
    }

    private void HandleQuestCompleted(QuestProgress p)
    {
        if (VillageTrustEvents.QuestBonus.TryGetValue(
                p.Quest.id,
                out var bonus) &&
            p.Quest.trustReward == 0)
        {
            AddOnce(
                bonus.key,
                bonus.amount,
                bonus.reason
            );
        }

        if (p.RewardsCommitted)
            return;

        if (p.Quest.trustReward != 0)
        {
            Add(
                p.Quest.trustReward,
                "Hoàn thành: " + p.Quest.Title
            );
        }
    }

    private void HandleQuestFailed(QuestProgress p)
    {
        if (p.Quest.trustPenalty > 0)
        {
            Add(
                -p.Quest.trustPenalty,
                "Thất bại: " + p.Quest.Title
            );
        }
    }

    public int Add(int amount, string reason = "")
    {
        EnsureLoaded();

        if (amount == 0)
            return 0;

        int before = value;

        value = Mathf.Clamp(
            value + amount,
            MinValue,
            MaxValue
        );

        int applied = value - before;

        if (applied == 0)
            return 0;

        history.Add(new TrustChange
        {
            delta = applied,
            reason = reason ?? ""
        });

        if (history.Count > maxHistory)
        {
            history.RemoveRange(
                0,
                history.Count - maxHistory
            );
        }

        OnChanged?.Invoke(
            value,
            applied,
            reason ?? ""
        );

        Save();

        return applied;
    }

    public bool HasAwarded(string key)
    {
        EnsureLoaded();

        return !string.IsNullOrEmpty(key) &&
               awarded.Contains(key);
    }

    public int AddOnce(
        string key,
        int amount,
        string reason = "")
    {
        EnsureLoaded();

        if (string.IsNullOrEmpty(key))
            return Add(amount, reason);

        if (amount == 0 || !awarded.Add(key))
            return 0;

        int applied = Add(amount, reason);

        if (applied == 0)
            Save();

        return applied;
    }

    private void Save()
    {
        if (Application.isPlaying && autoSave)
            SaveSystem.Save(SaveKey, CreateSaveData());
    }

    public VillageTrustSaveData CreateSaveData()
    {
        EnsureLoaded();

        return new VillageTrustSaveData
        {
            value = value,

            history =
                new List<TrustChange>(history),

            awarded =
                new List<string>(awarded)
        };
    }

    internal VillageTrustSaveData CreateQuestRewardSaveData(
        QuestData quest,
        int? rewardOverride = null)
    {
        var data = CreateSaveData();

        int next = Mathf.Clamp(
            data.value +
            (rewardOverride ?? quest.trustReward),
            MinValue,
            MaxValue
        );

        if (next != data.value)
        {
            data.history.Add(new TrustChange
            {
                delta = next - data.value,
                reason = "Hoàn thành: " + quest.Title
            });

            while (data.history.Count > maxHistory &&
                   data.history.Count > 0)
            {
                data.history.RemoveAt(0);
            }
        }

        data.value = next;

        return data;
    }

    internal void ApplyCommittedQuestReward(
        QuestData quest,
        VillageTrustSaveData data)
    {
        int before = Value;

        LoadSaveData(data, false);

        int applied = value - before;

        if (applied != 0)
        {
            OnChanged?.Invoke(
                value,
                applied,
                "Hoàn thành: " + quest.Title
            );
        }
    }

    // Tao du lieu niem tin cho giao dich su kien.
    // Chua thay doi gia tri dang chay.
    internal VillageTrustSaveData CreateEventSaveData(
        params (string key, int amount, string reason)[] changes)
    {
        var data = CreateSaveData();

        var keys = new HashSet<string>(data.awarded);

        foreach (var change in changes)
        {
            if (change.amount == 0 ||
                string.IsNullOrEmpty(change.key) ||
                !keys.Add(change.key))
            {
                continue;
            }

            data.awarded.Add(change.key);

            int before = data.value;

            data.value = (int)Math.Max(
                MinValue,
                Math.Min(
                    MaxValue,
                    (long)before + change.amount
                )
            );

            int delta = data.value - before;

            if (delta != 0)
            {
                data.history.Add(new TrustChange
                {
                    delta = delta,
                    reason = change.reason ?? ""
                });
            }
        }

        if (data.history.Count > maxHistory)
        {
            data.history.RemoveRange(
                0,
                data.history.Count - maxHistory
            );
        }

        return data;
    }

    // Cap nhat niem tin sau khi SaveBatch thanh cong.
    internal void ApplyCommittedEventSaveData(
        VillageTrustSaveData data,
        string reason)
    {
        int before = Value;

        LoadSaveData(data, false);

        int delta = value - before;

        if (delta != 0)
        {
            OnChanged?.Invoke(
                value,
                delta,
                reason ?? ""
            );
        }
    }

    public void LoadSaveData(
        VillageTrustSaveData data,
        bool notify = true)
    {
        loaded = true;

        value = Mathf.Clamp(
            data != null ? data.value : startValue,
            MinValue,
            MaxValue
        );

        history.Clear();

        if (data?.history != null)
            history.AddRange(data.history);

        awarded.Clear();

        if (data?.awarded != null)
            awarded.UnionWith(data.awarded);

        if (notify)
            OnChanged?.Invoke(value, 0, "");
    }

    public void ResetToStart()
    {
        loaded = true;
        value = startValue;

        history.Clear();
        awarded.Clear();

        if (Application.isPlaying)
            SaveSystem.Delete(SaveKey);

        OnChanged?.Invoke(value, 0, "");
    }
}