using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tieng UI dung chung, file o Resources/Audio/UI (doi file = thay file cung ten, khong can sua scene).
/// - Hoan thanh nhiem vu: QuestComplete
/// - Niem Tin tang / giam: TrustUp / TrustDown
/// - Nhan vat pham vao tui: ItemPickup
/// - Mo tui do: InventoryOpen (InventoryUI goi)
/// - Mo bang nhiem vu: QuestOpen (QuestTrackerUI goi; chua co file QuestOpen thi dung InventoryOpen)
///
/// Tu nghe QuestManager / VillageTrustManager / InventoryManager khi chung co mat (khong tu tao manager).
/// Am luong theo thanh Hieu ung trong Cai dat. Van keu khi game dang dung (Time.timeScale = 0).
/// Nhieu tieng cung luc (xong quest -> +Niem Tin -> nhan thuong) duoc xep noi tiep nhau, khong de len nhau;
/// tieng nhat do bi bo qua neu ngay sau tieng "ting" (do thuong nhiem vu).
/// </summary>
public static class GameSfx
{
    public enum Sound
    {
        QuestComplete,
        TrustUp,
        TrustDown,
        ItemPickup,
        InventoryOpen,
        QuestOpen
    }

    private const string Folder = "Audio/UI/";
    // Khoang cach giua 2 tieng "thong bao" lien tiep
    private const float ChimeGap = 0.55f;
    // Tieng thong bao xep hang qua lau thi bo (vd hang loat quest that bai luc giao thua)
    private const float MaxQueueDelay = 1.6f;
    // Tieng nhat do ngay sau tieng thong bao -> bo
    private const float PickupAfterChimeIgnore = 0.6f;

    private static GameSfxHost host;
    private static readonly AudioClip[] clips = new AudioClip[6];
    private static readonly bool[] clipLoaded = new bool[6];
    private static float nextChimeTime;
    private static float lastChimeTime = -10f;
    private static float lastPlayTime = -10f;
    private static Sound lastSound;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        host = null;
        for (int i = 0; i < clips.Length; i++)
        {
            clips[i] = null;
            clipLoaded[i] = false;
        }
        nextChimeTime = 0f;
        lastChimeTime = -10f;
        lastPlayTime = -10f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureHost();
    }

    /// <summary>Am luong goc cua tung tieng (truoc khi nhan thanh Cai dat).</summary>
    public static float BaseVolume(Sound sound)
    {
        switch (sound)
        {
            case Sound.QuestComplete: return 0.8f;
            case Sound.TrustUp: return 0.7f;
            case Sound.TrustDown: return 0.75f;
            case Sound.ItemPickup: return 0.65f;
            default: return 0.6f;
        }
    }

    private static bool IsChime(Sound sound) =>
        sound == Sound.QuestComplete || sound == Sound.TrustUp || sound == Sound.TrustDown;

    /// <summary>
    /// Tinh do tre phat cho mot tieng (public de test). Tra ve -1 neu bo qua.
    /// nextChime / lastChime cap nhat khi tieng duoc nhan.
    /// </summary>
    public static float Schedule(Sound sound, float now, ref float nextChime, ref float lastChime)
    {
        if (!IsChime(sound))
        {
            if (sound == Sound.ItemPickup && now - lastChime < PickupAfterChimeIgnore)
                return -1f;
            return 0f;
        }

        float start = Mathf.Max(now, nextChime);
        float delay = start - now;
        if (delay > MaxQueueDelay)
            return -1f;

        nextChime = start + ChimeGap;
        lastChime = start;
        return delay;
    }

    public static void Play(Sound sound)
    {
        if (!Application.isPlaying)
            return;

        float now = Time.unscaledTime;
        // Cung mot tieng 2 lan trong 1 khung hinh (vd 2 vat pham cung luc) -> 1 lan
        if (sound == lastSound && now - lastPlayTime < 0.05f)
            return;

        var clip = GetClip(sound);
        if (clip == null)
            return;

        float delay = Schedule(sound, now, ref nextChimeTime, ref lastChimeTime);
        if (delay < 0f)
            return;

        lastSound = sound;
        lastPlayTime = now;
        EnsureHost().Play(clip, BaseVolume(sound) * GameSettings.GetVolume(AudioChannel.Sfx), delay);
    }

    private static AudioClip GetClip(Sound sound)
    {
        int i = (int)sound;
        if (!clipLoaded[i])
        {
            clipLoaded[i] = true;
            clips[i] = Resources.Load<AudioClip>(Folder + sound);
            if (clips[i] == null && sound == Sound.QuestOpen)
                clips[i] = Resources.Load<AudioClip>(Folder + Sound.InventoryOpen);
            if (clips[i] == null)
                Debug.LogWarning("[GameSfx] Thieu file Resources/" + Folder + sound);
        }
        return clips[i];
    }

    private static GameSfxHost EnsureHost()
    {
        if (host == null)
        {
            var go = new GameObject("GameSfx");
            Object.DontDestroyOnLoad(go);
            host = go.AddComponent<GameSfxHost>();
        }
        return host;
    }
}

/// <summary>Giu cac AudioSource 2D cua GameSfx va noi vao cac manager khi chung xuat hien.</summary>
public class GameSfxHost : MonoBehaviour
{
    private const int PoolSize = 6;
    private const float HookPollSeconds = 0.5f;

    private readonly AudioSource[] pool = new AudioSource[PoolSize];
    private int nextSource;
    private float pollTimer;

    private QuestManager quests;
    private VillageTrustManager trust;
    private InventoryManager inventory;

    private void Awake()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var child = new GameObject("Sfx " + i);
            child.transform.SetParent(transform, false);
            // GameSettings khong quan nguon nay: am luong da nhan san luc phat
            child.AddComponent<AudioChannelTag>().Configure(AudioChannel.Sfx, true);
            var source = child.GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            pool[i] = source;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Hook(null, null, null);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => pollTimer = 0f;

    private void Update()
    {
        pollTimer -= Time.unscaledDeltaTime;
        if (pollTimer > 0f)
            return;
        pollTimer = HookPollSeconds;

        // Chi noi vao manager da co, khong goi .Instance (se tu tao manager o man menu)
        var q = quests != null ? quests : FindFirstObjectByType<QuestManager>();
        var t = trust != null ? trust : FindFirstObjectByType<VillageTrustManager>();
        var inv = inventory != null ? inventory : FindFirstObjectByType<InventoryManager>();
        Hook(q, t, inv);
    }

    private void Hook(QuestManager q, VillageTrustManager t, InventoryManager inv)
    {
        if (q != quests)
        {
            if (quests != null) quests.OnQuestCompleted -= HandleQuestCompleted;
            quests = q;
            if (quests != null) quests.OnQuestCompleted += HandleQuestCompleted;
        }
        if (t != trust)
        {
            if (trust != null) trust.OnChanged -= HandleTrustChanged;
            trust = t;
            if (trust != null) trust.OnChanged += HandleTrustChanged;
        }
        if (inv != inventory)
        {
            if (inventory != null) inventory.OnItemAdded -= HandleItemAdded;
            inventory = inv;
            if (inventory != null) inventory.OnItemAdded += HandleItemAdded;
        }
    }

    private static void HandleQuestCompleted(QuestProgress _) => GameSfx.Play(GameSfx.Sound.QuestComplete);

    private static void HandleTrustChanged(int value, int delta, string reason)
    {
        // delta = 0: load save / New Game, khong keu
        if (delta > 0)
            GameSfx.Play(GameSfx.Sound.TrustUp);
        else if (delta < 0)
            GameSfx.Play(GameSfx.Sound.TrustDown);
    }

    private static void HandleItemAdded(ItemData item, int amount)
    {
        if (amount > 0)
            GameSfx.Play(GameSfx.Sound.ItemPickup);
    }

    public void Play(AudioClip clip, float volume, float delay)
    {
        // Tim nguon dang ranh, het thi lay vong tron
        AudioSource source = null;
        for (int i = 0; i < PoolSize; i++)
        {
            var candidate = pool[(nextSource + i) % PoolSize];
            if (!candidate.isPlaying)
            {
                source = candidate;
                break;
            }
        }
        if (source == null)
            source = pool[nextSource];
        nextSource = (nextSource + 1) % PoolSize;

        source.Stop();
        source.clip = clip;
        source.volume = volume;
        if (delay > 0.001f)
            source.PlayDelayed(delay);
        else
            source.Play();
    }
}
