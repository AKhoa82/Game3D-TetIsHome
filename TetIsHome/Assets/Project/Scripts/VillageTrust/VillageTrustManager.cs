using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Muc Niem Tin cua Lang, dung de chon 1 trong 3 ket thuc.</summary>
public enum VillageTrustTier
{
    /// <summary>Lang con xa cach: ket thuc buon.</summary>
    Low,
    /// <summary>Lang da quen dan: ket thuc binh thuong.</summary>
    Medium,
    /// <summary>Lang gan bo: ket thuc tot nhat, ca lang don Tet duoi cay mai.</summary>
    High
}

/// <summary>Mot lan tang / giam Niem Tin (de hien thong ke o man ket thuc).</summary>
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
    public List<TrustChange> history = new List<TrustChange>();
}

/// <summary>
/// Niem Tin Cua Lang (Village Trust), thang 0..100, giu xuyen Scene va tu luu.
/// - Hoan thanh nhiem vu: + QuestData.trustReward. That bai: - QuestData.trustPenalty.
/// - Su kien khac (lua chon hoi thoai, cho cho an, dap lua...): goi VillageTrustManager.Instance.Add(diem, "ly do").
/// Ket thuc game doc Tier (Thap / Trung binh / Cao).
/// </summary>
public class VillageTrustManager : MonoBehaviour
{
    private static VillageTrustManager instance;

    public static VillageTrustManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<VillageTrustManager>();
                if (instance == null)
                {
                    var obj = new GameObject("VillageTrustManager");
                    if (!Application.isPlaying)
                        obj.hideFlags = HideFlags.HideAndDontSave;
                    instance = obj.AddComponent<VillageTrustManager>();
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
    [SerializeField, Range(MinValue, MaxValue)] private int startValue = 30;
    [Tooltip("Tu muc nay tro len la 'Trung binh'")]
    [SerializeField, Range(MinValue, MaxValue)] private int mediumThreshold = 40;
    [Tooltip("Tu muc nay tro len la 'Cao' (ket thuc tot nhat)")]
    [SerializeField, Range(MinValue, MaxValue)] private int highThreshold = 70;

    [Header("Luu")]
    [SerializeField] private bool autoSave = true;
    [SerializeField, Min(1)] private int maxHistory = 50;

    private int value;
    private readonly List<TrustChange> history = new List<TrustChange>();
    private QuestManager hookedQuests;
    private bool loaded;

    /// <summary>Niem Tin thay doi: (gia tri moi, so diem vua cong/tru, ly do).</summary>
    public event Action<int, int, string> OnChanged;

    public int Value
    {
        get
        {
            EnsureLoaded();
            return value;
        }
    }

    public float Normalized => Mathf.InverseLerp(MinValue, MaxValue, Value);
    public IReadOnlyList<TrustChange> History => history;
    public int MediumThreshold => mediumThreshold;
    public int HighThreshold => highThreshold;

    public VillageTrustTier Tier => TierOf(Value);

    public VillageTrustTier TierOf(int trust)
    {
        if (trust >= highThreshold)
            return VillageTrustTier.High;
        return trust >= mediumThreshold ? VillageTrustTier.Medium : VillageTrustTier.Low;
    }

    public static string TierLabel(VillageTrustTier tier)
    {
        switch (tier)
        {
            case VillageTrustTier.High: return "Gắn bó";
            case VillageTrustTier.Medium: return "Thân quen";
            default: return "Xa cách";
        }
    }

    // ------------------------------------------------------------------ khoi tao

    // Tao som ngay khi vao game de khong bo lo su kien hoan thanh nhiem vu nao
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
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
            hookedQuests.OnQuestCompleted -= HandleQuestCompleted;
            hookedQuests.OnQuestFailed -= HandleQuestFailed;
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

        if (Application.isPlaying && autoSave && SaveSystem.TryLoad(SaveKey, out VillageTrustSaveData data))
            LoadSaveData(data, false);
    }

    /// <summary>Nghe QuestManager de tu cong / tru diem khi xong hoac hong nhiem vu.</summary>
    public void HookQuests()
    {
        var quests = QuestManager.Instance;
        if (hookedQuests == quests)
            return;

        if (hookedQuests != null)
        {
            hookedQuests.OnQuestCompleted -= HandleQuestCompleted;
            hookedQuests.OnQuestFailed -= HandleQuestFailed;
        }

        hookedQuests = quests;
        hookedQuests.OnQuestCompleted += HandleQuestCompleted;
        hookedQuests.OnQuestFailed += HandleQuestFailed;
    }

    private void HandleQuestCompleted(QuestProgress p)
    {
        if (p.RewardsCommitted)
            return;
        if (p.Quest.trustReward != 0)
            Add(p.Quest.trustReward, "Hoàn thành: " + p.Quest.Title);
    }

    private void HandleQuestFailed(QuestProgress p)
    {
        if (p.Quest.trustPenalty > 0)
            Add(-p.Quest.trustPenalty, "Thất bại: " + p.Quest.Title);
    }

    // ------------------------------------------------------------------ tang / giam

    /// <summary>Cong (so duong) hoac tru (so am) Niem Tin. Tra ve so diem thuc su thay doi (sau khi gioi han 0..100).</summary>
    public int Add(int amount, string reason = "")
    {
        EnsureLoaded();
        if (amount == 0)
            return 0;

        int before = value;
        value = Mathf.Clamp(value + amount, MinValue, MaxValue);
        int applied = value - before;

        if (applied == 0)
            return 0;

        history.Add(new TrustChange { delta = applied, reason = reason ?? "" });
        if (history.Count > maxHistory)
            history.RemoveRange(0, history.Count - maxHistory);

        OnChanged?.Invoke(value, applied, reason ?? "");
        Save();
        return applied;
    }

    // ------------------------------------------------------------------ luu / nap

    private void Save()
    {
        if (Application.isPlaying && autoSave)
            SaveSystem.Save(SaveKey, CreateSaveData());
    }

    public VillageTrustSaveData CreateSaveData()
    {
        EnsureLoaded();
        return new VillageTrustSaveData { value = value, history = new List<TrustChange>(history) };
    }

    /// <summary>Prepare a reward snapshot without publishing or saving a partial turn-in.</summary>
    internal VillageTrustSaveData CreateQuestRewardSaveData(QuestData quest)
    {
        var data = CreateSaveData();
        int next = Mathf.Clamp(data.value + quest.trustReward, MinValue, MaxValue);
        if (next != data.value)
        {
            data.history.Add(new TrustChange { delta = next - data.value, reason = "Hoàn thành: " + quest.Title });
            while (data.history.Count > maxHistory && data.history.Count > 0)
                data.history.RemoveAt(0);
        }
        data.value = next;
        return data;
    }

    internal void ApplyCommittedQuestReward(QuestData quest, VillageTrustSaveData data)
    {
        int before = Value;
        LoadSaveData(data, false);
        int applied = value - before;
        if (applied != 0)
            OnChanged?.Invoke(value, applied, "Hoàn thành: " + quest.Title);
    }

    public void LoadSaveData(VillageTrustSaveData data, bool notify = true)
    {
        loaded = true;
        value = Mathf.Clamp(data != null ? data.value : startValue, MinValue, MaxValue);
        history.Clear();
        if (data?.history != null)
            history.AddRange(data.history);

        if (notify)
            OnChanged?.Invoke(value, 0, "");
    }

    /// <summary>Ve diem khoi dau va xoa file luu (dung cho New Game).</summary>
    public void ResetToStart()
    {
        loaded = true;
        value = startValue;
        history.Clear();
        if (Application.isPlaying)
            SaveSystem.Delete(SaveKey); // chay test trong Editor khong dong vao file luu that
        OnChanged?.Invoke(value, 0, "");
    }
}
