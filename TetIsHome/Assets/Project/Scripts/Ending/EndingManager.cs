using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>3 ket thuc theo kich ban (muc 17: tinh Village Trust).</summary>
public enum EndingType
{
    /// <summary>Trust &gt;= 80: Tet tron ven.</summary>
    A,
    /// <summary>Trust 50-79: mot mua Tet binh yen.</summary>
    B,
    /// <summary>Trust &lt; 50: Tet vang.</summary>
    C
}

/// <summary>Ket qua van choi luc ket thuc (luu lai, man ket thuc doc de hien thong ke).</summary>
[Serializable]
public class EndingSaveData
{
    public int version = 1;
    public EndingType ending;
    public int trust;
    public int questsCompleted;
    public int questsFailed;
    public int questsTotal;
    /// <summary>Cac ket thuc da xem trong van nay (xem lai bang "Choi tiep" / menu debug).</summary>
    public List<EndingType> seen = new List<EndingType>();
}

/// <summary>
/// Ending System: chon 1 trong 3 ket thuc theo Niem Tin cua lang va chuyen sang man ket thuc.
///
/// - Mac dinh: dem giao thua (30 Tet) dong ho cham 23:59 -> tu ket thuc (DayNightManager.OnMidnight).
///   Nap file luu da qua 23:59 thi cung ket thuc luon.
/// - Tran Final Defense (khu 13, neu lam): goi HoldForFinalDefense() khi bat dau tran de giu lai,
///   danh xong Mini-Boss thi goi TriggerEnding().
/// - Truoc khi chon, cac viec con dang lam bi tinh that bai (DayNightManager.ResolveUnfinishedQuests).
/// - Co scene "07_Ending" trong Build Settings thi nap scene do, khong thi chieu de len map hien tai.
///   EndingSequence (tu tao) lo phan trinh dien + Credits roi ve man hinh chinh.
/// </summary>
public class EndingManager : MonoBehaviour
{
    public const string SaveKey = "ending";
    public const string EndingSceneName = "07_Ending";

    private static EndingManager instance;
    private static int finalDefenseHolds;

    public static EndingManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<EndingManager>();
                if (instance == null)
                {
                    var obj = new GameObject("EndingManager");
                    if (!Application.isPlaying)
                        obj.hideFlags = HideFlags.HideAndDontSave;
                    instance = obj.AddComponent<EndingManager>();
                }
            }

            return instance;
        }
    }

    private DayNightManager hookedDayNight;
    private bool triggered;
    private bool frozeClock;
    private EndingSaveData result;

    /// <summary>Da chon ket thuc (truoc khi nap scene ket thuc). Khu 12/13 hay Camera ket thuc co the nghe.</summary>
    public event Action<EndingType> OnEndingChosen;

    /// <summary>Ket qua cua lan ket thuc gan nhat (null neu chua ket thuc).</summary>
    public EndingSaveData Result => result;
    public bool HasTriggered => triggered;

    /// <summary>Dang giu ket thuc cho tran Final Defense.</summary>
    public static bool IsHeldForFinalDefense => finalDefenseHolds > 0;

    // ------------------------------------------------------------------ chon ket thuc

    /// <summary>Ket thuc ung voi muc Niem Tin (High = A, Medium = B, Low = C).</summary>
    public static EndingType EndingFor(VillageTrustTier tier)
    {
        switch (tier)
        {
            case VillageTrustTier.High: return EndingType.A;
            case VillageTrustTier.Medium: return EndingType.B;
            default: return EndingType.C;
        }
    }

    /// <summary>Ket thuc ung voi so diem, theo nguong cua VillageTrustManager (mac dinh 50 / 80).</summary>
    public static EndingType EndingFor(int trust)
    {
        return EndingFor(VillageTrustManager.Instance.TierOf(trust));
    }

    /// <summary>Tinh ket qua van choi bay gio (khong luu, khong chuyen scene).</summary>
    public static EndingSaveData Evaluate()
    {
        var quests = QuestManager.Instance;
        int trust = VillageTrustManager.Instance.Value;
        return new EndingSaveData
        {
            ending = EndingFor(trust),
            trust = trust,
            questsCompleted = quests.GetQuests(QuestState.Completed).Count,
            questsFailed = quests.GetQuests(QuestState.Failed).Count,
            questsTotal = QuestDatabase.AllInOrder().Count
        };
    }

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        finalDefenseHolds = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        Instance.HookDayNight();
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
            if (SaveSystem.TryLoad(SaveKey, out EndingSaveData saved))
                result = saved;
        }
    }

    private void Start()
    {
        HookDayNight();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (hookedDayNight != null)
            hookedDayNight.OnMidnight -= HandleMidnight;
        if (instance == this)
            instance = null;
    }

    public void HookDayNight()
    {
        var dayNight = DayNightManager.Instance;
        if (hookedDayNight == dayNight)
            return;

        if (hookedDayNight != null)
            hookedDayNight.OnMidnight -= HandleMidnight;

        hookedDayNight = dayNight;
        hookedDayNight.OnMidnight += HandleMidnight;
    }

    private void HandleMidnight()
    {
        if (!IsHeldForFinalDefense)
            TriggerEnding();
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        // Ve man hinh chinh / vao map moi: cho phep ket thuc lai (vd "Choi tiep" sau khi da xem ket thuc)
        if (scene.name != EndingSceneName)
        {
            triggered = false;
            if (frozeClock)
            {
                frozeClock = false;
                DayNightManager.Instance.Frozen = false;
            }
        }

        // Nap file luu da qua 23:59 dem giao thua -> van choi da xong, chieu ket thuc
        if (GameProgress.SceneHasPlayer(scene) && DayNightManager.Instance.ReachedMidnight && !IsHeldForFinalDefense)
            TriggerEnding();
    }

    // ------------------------------------------------------------------ Final Defense (khu 13)

    /// <summary>Khu 13 goi khi bat dau tran: 23:59 se khong tu ket thuc nua, cho TriggerEnding().</summary>
    public static void HoldForFinalDefense()
    {
        finalDefenseHolds++;
    }

    /// <summary>Huy giu (vd tran bi huy). Neu da qua 23:59 va khong con ai giu thi ket thuc luon.</summary>
    public static void ReleaseFinalDefenseHold()
    {
        if (finalDefenseHolds == 0)
            return;

        finalDefenseHolds--;
        if (finalDefenseHolds == 0 && Application.isPlaying && DayNightManager.Instance.ReachedMidnight)
            Instance.TriggerEnding();
    }

    // ------------------------------------------------------------------ ket thuc

    /// <summary>
    /// Chot van choi theo Niem Tin hien tai va chuyen sang man ket thuc. Goi nhieu lan chi chay 1 lan.
    /// Tra ve false neu dang ket thuc roi.
    /// </summary>
    public bool TriggerEnding()
    {
        if (triggered)
            return false;

        triggered = true;
        finalDefenseHolds = 0;

        // Viec chua xong tinh that bai truoc khi tinh diem (khong lam gi neu da chot luc giao thua)
        var dayNight = DayNightManager.Instance;
        dayNight.ResolveUnfinishedQuests();
        if (!dayNight.Frozen)
        {
            dayNight.Frozen = true;
            frozeClock = true;
        }

        var data = Evaluate();
        if (result?.seen != null)
            data.seen.AddRange(result.seen);
        if (!data.seen.Contains(data.ending))
            data.seen.Add(data.ending);
        result = data;

        if (Application.isPlaying)
            SaveSystem.Save(SaveKey, data);

        Debug.Log("[Ending] Niem Tin " + data.trust + " -> ket thuc " + data.ending + " (" +
                  EndingContent.For(data.ending).title + "), xong " + data.questsCompleted + "/" + data.questsTotal +
                  " viec, hong " + data.questsFailed);
        OnEndingChosen?.Invoke(data.ending);

        if (Application.isPlaying)
            ShowEnding();
        return true;
    }

    /// <summary>Xem thu mot ket thuc (menu debug), khong doi Niem Tin.</summary>
    public void Preview(EndingType ending)
    {
        var data = Evaluate();
        data.ending = ending;
        result = data;
        triggered = true;
        if (Application.isPlaying)
            ShowEnding();
    }

    private void ShowEnding()
    {
        if (Application.CanStreamedLevelBeLoaded(EndingSceneName))
        {
            if (!LoadingScreen.Load(EndingSceneName))
                SceneManager.LoadScene(EndingSceneName, LoadSceneMode.Single);
        }
        else
        {
            // Chua co scene 07_Ending: chieu de len map hien tai
            Debug.LogWarning("[Ending] Chua co scene " + EndingSceneName + " trong Build Settings, chieu ket thuc tren map hien tai.");
            EndingSequence.Play(result);
        }
    }

    /// <summary>New Game: quen ket qua cu (file luu da bi GameProgress.StartNewGame xoa).</summary>
    public static void ResetForNewGame()
    {
        finalDefenseHolds = 0;
        if (instance == null)
            return;

        instance.triggered = false;
        instance.result = null;
    }
}
