using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Moc ket thuc mot ngay: du cac quest nay hoan thanh thi ngay do ket thuc.</summary>
[Serializable]
public class DayMilestone
{
    [Tooltip("Ngay ap dung (28, 29, 30)")]
    public int day;
    [Tooltip("Cac quest phai hoan thanh de ket thuc ngay nay")]
    public List<string> requiredQuestIds = new List<string>();
}

[Serializable]
public class DayNightSaveData
{
    public int version = 1;
    public int day = -1;
    public float minutes = -1f;
    public bool newYearsEve;
}

/// <summary>
/// Thoi gian trong game: 28 Tet -> 29 Tet -> 30 Tet (dem giao thua). Giu xuyen Scene va tu luu.
///
/// - Trong ngay: dong ho chay tu DayStart, dung lai o luc hoang hon (DuskHold) cho toi khi xong viec.
/// - Xong cac quest moc cua ngay (DayMilestone): troi toi nhanh -> man hinh toi -> sang ngay moi.
///   Neu moc da xong tu truoc (lam truoc tu hom qua): dau ngay bao "toi som", cho nguoi choi doneDayGraceSeconds
///   (giay choi that, khong tinh luc mo menu / hoi thoai) roi het ngay luon, khong bat cho toi 21:00.
/// - 30 Tet: giao thua LUON la 23:59. Khong het ngay som; 19:00 troi vao dem 30 (IsNewYearsEve), dong ho van chay thuong.
///   Toi 21:00 (eveSkipFromMinutes) ma da xong het viec: tua nhanh toi 23:59 (xong sau 21:00 thi tua ngay luc xong).
///   Con viec chua xong: chay thuong toi 23:59, luc do viec con do moi tinh that bai.
///
/// He thong khac doc: Day, Minutes, Hour, NightFactor, IsNewYearsEve; nghe OnDayStarted / OnNewYearsEve.
/// Anh sang trong map do DayNightLighting lo (tu tao o map co Player).
/// </summary>
public class DayNightManager : MonoBehaviour
{
    public enum Phase
    {
        /// <summary>Ban ngay, dong ho chay binh thuong.</summary>
        Day,
        /// <summary>Xong viec trong ngay: dong ho tua nhanh toi dem.</summary>
        Dusk,
        /// <summary>Man hinh toi dan, doi sang ngay moi, sang dan.</summary>
        Sleep,
        /// <summary>Dem giao thua (30 Tet), dong ho chay toi 23:59.</summary>
        NewYearsEve
    }

    private static DayNightManager instance;

    public static DayNightManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<DayNightManager>();
                if (instance == null)
                {
                    var obj = new GameObject("DayNightManager");
                    if (!Application.isPlaying)
                        obj.hideFlags = HideFlags.HideAndDontSave;
                    instance = obj.AddComponent<DayNightManager>();
                }
            }

            return instance;
        }
    }

    public const string SaveKey = "daynight";
    public const int FirstDay = 28;
    public const int LastDay = 30;
    public const float MinutesPerDay = 24f * 60f;
    /// <summary>Cho Tet (MapCho) tan luc 16:00: NPC o cho ve nha (DayNightSceneSettings cua MapCho, menu NPC 29).</summary>
    public const float MarketCloseMinutes = 16f * 60f;

    [Header("Thoi gian")]
    [Tooltip("So giay that cho 1 gio trong game (90 = 1 ngay 06:30 -> 21:00 mat ~22 phut)")]
    [SerializeField, Min(1f)] private float secondsPerGameHour = 90f;
    [Tooltip("Gio bat dau moi ngay (phut tu 00:00). 390 = 06:30")]
    [SerializeField, Range(0f, 1439f)] private float dayStartMinutes = 6f * 60f + 30f;
    [Tooltip("Toi gio nay thi het ngay (man den -> tong ket -> ngay moi), du chua xong viec. 1260 = 21:00. " +
             "Viec chua xong van lam tiep duoc o ngay sau; toi dem giao thua moi tinh that bai.")]
    [SerializeField, Range(0f, 1439f)] private float duskHoldMinutes = 21f * 60f;
    [Tooltip("Gio troi toi han sau khi xong viec (truoc khi ngu). 1290 = 21:30")]
    [SerializeField, Range(0f, 1439f)] private float nightMinutes = 21f * 60f + 30f;
    [Tooltip("Gio bat dau dem giao thua (30 Tet). 1140 = 19:00")]
    [SerializeField, Range(0f, 1439f)] private float newYearsEveStartMinutes = 19f * 60f;
    [Tooltip("Dem giao thua: tu gio nay neu da xong het viec thi tua nhanh toi 23:59. 1260 = 21:00")]
    [SerializeField, Range(0f, 1439f)] private float eveSkipFromMinutes = 21f * 60f;
    [Tooltip("NPC ve nha tu gio nay (troi da toi tu 18:00 nhung lang van con nguoi toi 20:00). 1200 = 20:00")]
    [SerializeField, Range(0f, 1439f)] private float npcHomeMinutes = 20f * 60f;
    [Tooltip("Toc do tua nhanh luc chuyen sang dem (phut game moi giay that)")]
    [SerializeField, Min(1f)] private float fastForwardMinutesPerSecond = 75f;

    [Header("Chuyen ngay")]
    [Tooltip("Tat = chi sang ngay moi khi goi Sleep() (vd: tuong tac voi giuong)")]
    [SerializeField] private bool autoAdvanceDay = true;
    [SerializeField, Min(0f)] private float sleepFadeSeconds = 1.2f;
    [SerializeField, Min(0f)] private float sleepBlackSeconds = 0.8f;
    [Tooltip("Viec cua ngay da xong tu truoc: cho bay nhieu giay choi that roi troi toi (khong phai doi toi 21:00)")]
    [SerializeField, Min(0f)] private float doneDayGraceSeconds = 30f;
    [Tooltip("Bao truoc bao nhieu phut game truoc khi het ngay (30 = 17:00 bao 'troi sap toi'). 0 = khong bao")]
    [SerializeField, Min(0f)] private float duskWarningMinutes = 30f;

    [Header("Moc tung ngay")]
    [SerializeField] private List<DayMilestone> milestones = DefaultMilestones();

    [Header("Luu")]
    [SerializeField] private bool autoSave = true;
    [SerializeField, Min(1f)] private float saveIntervalSeconds = 10f;

    private int day = FirstDay;
    private float minutes;
    private Phase phase = Phase.Day;
    private float sleepTimer;
    private float duskTarget;
    private float duskSpeed;
    private bool loaded;
    private bool dirty;
    private float nextSaveAt;
    private bool inGameplayScene;
    private QuestManager hookedQuests;
    private bool eveQuestsResolved;
    private bool eveFastForward;
    private float doneDayTimer;
    private bool nightFallenRaised;

    /// <summary>Dung dong ho (menu debug / cinematic). Khong luu vao file.</summary>
    public bool Frozen { get; set; }

    /// <summary>Bat dau mot ngay moi (sau man hinh toi, hoac khi New Game / nap file).</summary>
    public event Action<int> OnDayStarted;
    /// <summary>Xong viec trong ngay, troi bat dau toi.</summary>
    public event Action<int> OnDayEnding;
    /// <summary>Bat dau dem giao thua (30 Tet).</summary>
    public event Action OnNewYearsEve;
    /// <summary>Dong ho cham 23:59 dem 30 (dung cho su kien giao thua / Final Defense).</summary>
    public event Action OnMidnight;
    /// <summary>
    /// Con duskWarningMinutes phut nua la het ngay (20:30); 30 Tet: con 30 phut nua la giao thua (23:29,
    /// khi khong tua nhanh). HUD bao "sap het ngay" / "sap giao thua".
    /// </summary>
    public event Action<int> OnDuskWarning;
    /// <summary>Dem 30 Tet, da xong het viec: bat dau tua nhanh toi giao thua 23:59.</summary>
    public event Action OnEveFastForward;
    /// <summary>Man hinh vua den han luc chuyen ngay, ngay cu CHUA doi (HUD hien tong ket ngay nay).</summary>
    public event Action<int> OnNightFallen;

    /// <summary>
    /// Dat true de giu man den (chua sang ngay moi) - vd dang hien bang tong ket ngay, cho nguoi choi bam phim.
    /// Dat lai false thi chuyen ngay tiep. Khong luu vao file.
    /// </summary>
    public bool HoldAtNight { get; set; }

    public static List<DayMilestone> DefaultMilestones()
    {
        return new List<DayMilestone>
        {
            // 28 Tet: o nha ba - don mai nha, duoi chuot
            new DayMilestone { day = 28, requiredQuestIds = new List<string> { "don_mai_nha", "duoi_chuot" } },
            // 29 Tet: ra cho hoa, xin chu ong do, goi banh chung
            new DayMilestone { day = 29, requiredQuestIds = new List<string> { "cho_hoa", "net_chu", "noi_banh" } },
            // 30 Tet: li xi, treo den long, hai loc -> dem giao thua
            new DayMilestone { day = 30, requiredQuestIds = new List<string> { "li_xi", "den_long", "hai_loc" } },
        };
    }

    // ------------------------------------------------------------------ doc

    public int Day { get { EnsureLoaded(); return day; } }
    public float Minutes { get { EnsureLoaded(); return minutes; } }
    public float Hour => Minutes / 60f;
    public Phase CurrentPhase { get { EnsureLoaded(); return phase; } }
    public bool IsNewYearsEve => CurrentPhase == Phase.NewYearsEve;
    public bool AutoAdvanceDay { get => autoAdvanceDay; set => autoAdvanceDay = value; }
    public IReadOnlyList<DayMilestone> Milestones => milestones;
    public float DoneDayGraceSeconds { get => doneDayGraceSeconds; set => doneDayGraceSeconds = Mathf.Max(0f, value); }

    /// <summary>Do toi cua man hinh khi chuyen ngay (0 = binh thuong, 1 = den hoan toan).</summary>
    public float SleepFade
    {
        get
        {
            if (phase != Phase.Sleep)
                return 0f;
            float fade = Mathf.Max(0.0001f, sleepFadeSeconds);
            float t = sleepTimer;
            if (t < fade) return t / fade;
            t -= fade;
            if (t < sleepBlackSeconds) return 1f;
            t -= sleepBlackSeconds;
            return 1f - Mathf.Clamp01(t / fade);
        }
    }

    /// <summary>Do cao mat troi: -1 (nua dem) .. 1 (trua). 06:00 / 18:00 = 0.</summary>
    public static float SunHeightAt(float minuteOfDay)
    {
        return Mathf.Sin((minuteOfDay / MinutesPerDay * 360f - 90f) * Mathf.Deg2Rad);
    }

    /// <summary>0 = ban ngay, 1 = dem. Chuyen mem quanh binh minh / hoang hon.</summary>
    public static float NightFactorAt(float minuteOfDay)
    {
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.12f, 0.12f, SunHeightAt(minuteOfDay)));
    }

    public float NightFactor => NightFactorAt(Minutes);

    /// <summary>Dem giao thua da toi 23:59 (dong ho dung han).</summary>
    public bool ReachedMidnight => IsNewYearsEve && Minutes >= MinutesPerDay - 1f;
    public bool IsNight => NightFactor > 0.5f;

    /// <summary>
    /// NPC da ve nha chua: tu 20:00 toi luc bat dau ngay moi. Tach khoi IsNight (anh sang, den long tu 18:00)
    /// de buoi toi 18:00-20:00 van con nguoi trong lang (ngay het luc 21:00).
    /// </summary>
    public bool NpcsAtHome => NpcsAtHomeAt(Minutes, npcHomeMinutes, dayStartMinutes);

    /// <summary>Nhu NpcsAtHome nhung voi gio ve rieng cua mot map (homeAtOverride &lt; 0 = gio chung).</summary>
    public bool NpcsAtHomeWith(float homeAtOverride) =>
        NpcsAtHomeAt(Minutes, homeAtOverride >= 0f ? homeAtOverride : npcHomeMinutes, dayStartMinutes);

    public static bool NpcsAtHomeAt(float minuteOfDay, float homeAt, float dayStart) =>
        minuteOfDay >= homeAt || minuteOfDay < dayStart;

    public static string DayLabel(int day) => day + " Tết";

    /// <summary>Gio het ngay: 21:00; rieng 30 Tet het luc vao dem giao thua (19:00).</summary>
    public float DayEndMinutes(int forDay) =>
        forDay >= LastDay ? Mathf.Min(duskHoldMinutes, newYearsEveStartMinutes) : duskHoldMinutes;

    public static string ClockLabel(float minuteOfDay)
    {
        int total = Mathf.Clamp(Mathf.FloorToInt(minuteOfDay), 0, (int)MinutesPerDay - 1);
        return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
    }

    public static string PeriodLabel(float minuteOfDay)
    {
        float h = minuteOfDay / 60f;
        if (h < 4f) return "Đêm";
        if (h < 10.5f) return "Sáng";
        if (h < 13f) return "Trưa";
        if (h < 18f) return "Chiều";
        if (h < 22f) return "Tối";
        return "Đêm";
    }

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var manager = Instance;
        manager.HookQuests();
        manager.HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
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
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        EnsureLoaded();
    }

    private void Start()
    {
        HookQuests();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (hookedQuests != null)
            hookedQuests.OnQuestCompleted -= HandleQuestCompleted;
        if (instance == this)
            instance = null;
    }

    private void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;
        SetStartState();

        if (Application.isPlaying && autoSave && SaveSystem.TryLoad(SaveKey, out DayNightSaveData data))
            LoadSaveData(data, false);
    }

    private void SetStartState()
    {
        day = FirstDay;
        minutes = dayStartMinutes;
        phase = Phase.Day;
        sleepTimer = 0f;
        eveQuestsResolved = false;
        eveFastForward = false;
        doneDayTimer = 0f;
        Frozen = false;
    }

    public void HookQuests()
    {
        var quests = QuestManager.Instance;
        if (hookedQuests == quests)
            return;

        if (hookedQuests != null)
            hookedQuests.OnQuestCompleted -= HandleQuestCompleted;

        hookedQuests = quests;
        hookedQuests.OnQuestCompleted += HandleQuestCompleted;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        inGameplayScene = GameProgress.SceneHasPlayer(scene);
        if (!inGameplayScene)
            return;

        // Moi map choi tu co bo dieu khien anh sang (tu huy khi doi map)
        if (FindFirstObjectByType<DayNightLighting>() == null)
        {
            var go = new GameObject("DayNightLighting");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<DayNightLighting>();
            go.AddComponent<LanternNightGlow>(); // thap den long ban dem (khong sua scene)
        }

        Save();
    }

    private void HandleQuestCompleted(QuestProgress p)
    {
        // Xong moc ngay luc dang ban ngay -> troi toi ngay (30 Tet thi khong: doi toi dem giao thua)
        if (phase == Phase.Day && autoAdvanceDay && day < LastDay && IsMilestoneMet(day))
            BeginDusk();

        // Dem giao thua sau 21:00: vua xong viec cuoi cung -> tua nhanh toi 23:59
        if (phase == Phase.NewYearsEve && !eveFastForward && CanSkipEve())
            StartEveFastForward();
    }

    /// <summary>
    /// Da xong het viec cua Tet chua: moi quest moc cua 3 ngay (28, 29, 30) da hoan thanh va khong con quest nao dang lam.
    /// Dung de quyet dinh dem giao thua co tua thang toi 23:59 khong.
    /// </summary>
    public bool IsAllWorkDone()
    {
        var quests = QuestManager.Instance;
        // Nhiem vu phu dang lam do khong tinh: bo qua cung khong sao
        foreach (var active in quests.GetQuests(QuestState.Active))
        {
            if (active.Quest != null && !active.Quest.optional)
                return false;
        }

        if (milestones == null)
            return true;
        foreach (var m in milestones)
        {
            if (m?.requiredQuestIds == null)
                continue;
            foreach (var id in m.requiredQuestIds)
            {
                if (!string.IsNullOrEmpty(id) && !quests.IsCompleted(id))
                    return false;
            }
        }
        return true;
    }

    // ------------------------------------------------------------------ dong ho

    private void Update()
    {
        if (!Application.isPlaying)
            return;

        // Dong ho chi chay trong map choi, khong chay khi mo menu / hoi thoai
        bool running = inGameplayScene && !UIState.IsMenuOpen && !Frozen;
        if (running || phase == Phase.Sleep)
            Tick(phase == Phase.Sleep ? Time.unscaledDeltaTime : Time.deltaTime);

        if (dirty && Time.unscaledTime >= nextSaveAt)
            Save();
    }

    /// <summary>Cho thoi gian troi dt giay that (public de test).</summary>
    public void Tick(float dt)
    {
        EnsureLoaded();
        if (dt <= 0f)
            return;

        switch (phase)
        {
            case Phase.Day:
            {
                // Viec hom nay da xong tu truoc: khong bat nguoi choi dung cho toi 21:00
                if (autoAdvanceDay && day < LastDay && IsMilestoneMet(day))
                {
                    doneDayTimer += dt;
                    if (doneDayTimer >= doneDayGraceSeconds)
                    {
                        BeginDusk();
                        break;
                    }
                }
                else
                {
                    doneDayTimer = 0f;
                }

                // Gio da duoc dat qua gio het ngay (SetTime) thi giu nguyen, khong keo nguoc
                float dayEnd = DayEndMinutes(day);
                if (minutes < dayEnd)
                {
                    float before = minutes;
                    minutes = Mathf.Min(dayEnd, minutes + dt * 60f / secondsPerGameHour);
                    MarkDirty();

                    float warnAt = dayEnd - duskWarningMinutes;
                    if (autoAdvanceDay && day < LastDay && duskWarningMinutes > 0f && before < warnAt && minutes >= warnAt)
                        OnDuskWarning?.Invoke(day);
                }

                // Het gio la het ngay, xong viec hay chua (chua xong: lam tiep ngay sau, giao thua moi tinh that bai).
                // Tat autoAdvanceDay: dong ho dung o gio het ngay cho toi khi goi Sleep().
                if (minutes >= dayEnd && autoAdvanceDay)
                    BeginDusk();
                break;
            }

            case Phase.Dusk:
            {
                minutes = Mathf.MoveTowards(minutes, duskTarget, dt * duskSpeed);
                MarkDirty();
                if (minutes >= duskTarget)
                {
                    if (day >= LastDay)
                        BeginNewYearsEve();
                    else
                        BeginSleep();
                }
                break;
            }

            case Phase.Sleep:
            {
                float fade = Mathf.Max(0.0001f, sleepFadeSeconds);
                float swapAt = fade + sleepBlackSeconds * 0.5f;
                bool wasBefore = sleepTimer < swapAt;
                sleepTimer += dt;

                // Vua den han: bao de HUD hien tong ket ngay cu; HoldAtNight thi dung o man den
                if (sleepTimer >= fade)
                {
                    if (!nightFallenRaised)
                    {
                        nightFallenRaised = true;
                        OnNightFallen?.Invoke(day);
                    }
                    if (HoldAtNight)
                    {
                        sleepTimer = fade;
                        break;
                    }
                }

                // Doi ngay luc man hinh dang den
                if (wasBefore && sleepTimer >= swapAt)
                {
                    day = Mathf.Min(LastDay, day + 1);
                    minutes = dayStartMinutes;
                    MarkDirty();
                    Save();
                    OpenQuestsOfToday();
                    OnDayStarted?.Invoke(day);
                }

                if (sleepTimer >= fade * 2f + sleepBlackSeconds)
                {
                    phase = Phase.Day;
                    sleepTimer = 0f;
                }
                break;
            }

            case Phase.NewYearsEve:
            {
                // Con viec: dong ho chay thuong de nguoi choi lam not. Xong het: tua nhanh toi 23:59.
                const float end = MinutesPerDay - 1f;
                bool wasBefore = minutes < end;
                float beforeEve = minutes;
                // (ke ca khi vua nap file luu dang o dem giao thua ma viec da xong het)
                if (!eveFastForward && CanSkipEve())
                    StartEveFastForward();
                float speed = eveFastForward
                    ? Mathf.Max(fastForwardMinutesPerSecond, (end - eveSkipFromMinutes) / 6f)
                    : 60f / secondsPerGameHour;
                minutes = Mathf.Min(end, minutes + dt * speed);
                MarkDirty();

                // Con 30 phut nua la giao thua (chi khi dong ho chay thuong - con viec chua xong)
                float eveWarnAt = end - duskWarningMinutes;
                if (!eveFastForward && duskWarningMinutes > 0f && beforeEve < eveWarnAt && minutes >= eveWarnAt)
                    OnDuskWarning?.Invoke(day);

                if (wasBefore && minutes >= end)
                    ReachMidnight();
                break;
            }
        }
    }

    // ------------------------------------------------------------------ chuyen ngay

    public bool IsMilestoneMet(int forDay)
    {
        var milestone = milestones?.Find(m => m != null && m.day == forDay);
        if (milestone == null || milestone.requiredQuestIds == null || milestone.requiredQuestIds.Count == 0)
            return false;

        var quests = QuestManager.Instance;
        foreach (var id in milestone.requiredQuestIds)
        {
            if (!string.IsNullOrEmpty(id) && !quests.IsCompleted(id))
                return false;
        }

        return true;
    }

    /// <summary>Ket thuc ngay ngay bay gio (vd: tuong tac voi giuong). Tra ve false neu dang chuyen / da la dem giao thua.</summary>
    public bool Sleep()
    {
        EnsureLoaded();
        if (phase != Phase.Day)
            return false;

        BeginDusk();
        return true;
    }

    private void BeginDusk()
    {
        if (phase != Phase.Day)
            return;

        phase = Phase.Dusk;
        doneDayTimer = 0f;
        // 30 Tet da xong het viec: tua thang toi giao thua (23:59) thay vi dung o 19:00
        float target = day >= LastDay ? newYearsEveStartMinutes : nightMinutes;
        duskTarget = Mathf.Max(minutes, target);
        // Tua nhanh nhung khong qua ~6 giay du dang o buoi sang
        duskSpeed = Mathf.Max(fastForwardMinutesPerSecond, (duskTarget - minutes) / 6f);
        MarkDirty();
        OnDayEnding?.Invoke(day);
    }

    private void BeginSleep()
    {
        phase = Phase.Sleep;
        sleepTimer = 0f;
        nightFallenRaised = false;
    }

    private void BeginNewYearsEve()
    {
        phase = Phase.NewYearsEve;
        minutes = Mathf.Max(minutes, newYearsEveStartMinutes);
        eveFastForward = false;
        MarkDirty();
        Save();
        OnNewYearsEve?.Invoke();
        if (CanSkipEve())
            StartEveFastForward();

        // Da tua toi 23:59 trong luc troi toi (xong het viec) -> giao thua luon
        if (minutes >= MinutesPerDay - 1f)
            ReachMidnight();
    }

    /// <summary>Dong ho cham 23:59 dem giao thua: viec con dang lam tinh that bai, roi bao giao thua.</summary>
    private void ReachMidnight()
    {
        minutes = MinutesPerDay - 1f;
        MarkDirty();
        Save();
        ResolveUnfinishedQuests();
        OnMidnight?.Invoke();
    }

    /// <summary>
    /// Giao thua (23:59): viec nao con dang lam tinh la that bai (tru Niem Tin theo QuestData.trustPenalty),
    /// nen ket thuc se kem tron ven hon. Chay mot lan (EndingManager goi lai khi nap file luu da qua 23:59).
    /// EndingManager goi lai truoc khi chon ket thuc (khong lam gi neu da chay).
    /// </summary>
    public void ResolveUnfinishedQuests()
    {
        if (eveQuestsResolved)
            return;

        eveQuestsResolved = true;
        var quests = QuestManager.Instance;
        int failed = 0;
        foreach (var p in quests.GetQuests(QuestState.Active))
        {
            // Nhiem vu phu chua xong: khong tinh that bai, khong tru Niem Tin
            if (p.Quest != null && p.Quest.optional)
                continue;
            if (quests.FailQuest(p.Quest.id))
                failed++;
        }

        if (failed > 0)
            Debug.Log("[DayNight] Dem giao thua: " + failed + " viec chua xong -> that bai");
    }

    /// <summary>Nhay thang toi mot ngay / gio (debug, cinematic, cot truyen).</summary>
    public void SetTime(int newDay, float newMinutes)
    {
        EnsureLoaded();
        int clampedDay = Mathf.Clamp(newDay, FirstDay, LastDay);
        bool dayChanged = clampedDay != day;
        day = clampedDay;
        minutes = Mathf.Clamp(newMinutes, 0f, MinutesPerDay - 1f);
        phase = Phase.Day;
        sleepTimer = 0f;
        eveQuestsResolved = false;
        eveFastForward = false;
        doneDayTimer = 0f;
        MarkDirty();
        Save();
        if (dayChanged)
        {
            OpenQuestsOfToday();
            OnDayStarted?.Invoke(day);
        }
    }

    /// <summary>Sang ngay moi: nhan cac quest co QuestData.availableFromDay = hom nay.</summary>
    private void OpenQuestsOfToday()
    {
        QuestManager.Instance.StartAvailableQuests();
    }

    /// <summary>Bat dau dem giao thua ngay (debug / cot truyen).</summary>
    private void StartEveFastForward()
    {
        eveFastForward = true;
        OnEveFastForward?.Invoke();
    }

    /// <summary>Dem giao thua da qua 21:00 va xong het viec: duoc tua thang toi 23:59.</summary>
    private bool CanSkipEve() => minutes >= eveSkipFromMinutes && IsAllWorkDone();

    public void StartNewYearsEveNow()
    {
        EnsureLoaded();
        day = LastDay;
        BeginNewYearsEve();
    }

    /// <summary>Thay moc chuyen ngay (dung cho test).</summary>
    public void SetMilestones(List<DayMilestone> list)
    {
        milestones = list ?? new List<DayMilestone>();
    }

    // ------------------------------------------------------------------ luu / nap

    private void MarkDirty()
    {
        if (!dirty) nextSaveAt = Time.unscaledTime + saveIntervalSeconds;
        dirty = true;
    }

    private void Save()
    {
        if (!Application.isPlaying || !autoSave)
        {
            dirty = false;
            return;
        }

        dirty = !SaveSystem.Save(SaveKey, CreateSaveData());
        if (dirty) nextSaveAt = Time.unscaledTime + saveIntervalSeconds;
    }

    private void OnApplicationQuit()
    {
        if (instance == this) Save();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && instance == this) Save();
    }

    public DayNightSaveData CreateSaveData()
    {
        EnsureLoaded();

        // Dang chuyen ngay: luu trang thai sau khi chuyen de nap lai khong bi ket giua chung
        if (phase == Phase.Dusk || phase == Phase.Sleep)
        {
            if (day >= LastDay)
                return new DayNightSaveData { day = LastDay, minutes = Mathf.Max(minutes, newYearsEveStartMinutes), newYearsEve = true };

            bool swapped = phase == Phase.Sleep && sleepTimer >= Mathf.Max(0.0001f, sleepFadeSeconds) + sleepBlackSeconds * 0.5f;
            return new DayNightSaveData { day = swapped ? day : Mathf.Min(LastDay, day + 1), minutes = dayStartMinutes };
        }

        return new DayNightSaveData { day = day, minutes = minutes, newYearsEve = phase == Phase.NewYearsEve };
    }

    public void LoadSaveData(DayNightSaveData data, bool notify = true)
    {
        loaded = true;
        if (data == null || data.day < FirstDay || data.day > LastDay || data.minutes < 0f || data.minutes >= MinutesPerDay)
        {
            SetStartState();
        }
        else
        {
            day = data.day;
            minutes = data.minutes;
            phase = data.newYearsEve && day == LastDay ? Phase.NewYearsEve : Phase.Day;
            eveQuestsResolved = false;
            eveFastForward = false; // Tick tu bat lai neu viec da xong het
            if (phase == Phase.Day)
                minutes = Mathf.Min(minutes, DayEndMinutes(day));
            sleepTimer = 0f;
            doneDayTimer = 0f;
        }

        dirty = false;
        if (notify)
            OnDayStarted?.Invoke(day);
    }

    /// <summary>Ve sang 28 Tet va xoa file luu (dung cho New Game).</summary>
    public void ResetToStart()
    {
        loaded = true;
        SetStartState();
        dirty = false;
        if (Application.isPlaying)
            SaveSystem.Delete(SaveKey);
        OnDayStarted?.Invoke(day);
    }
}
