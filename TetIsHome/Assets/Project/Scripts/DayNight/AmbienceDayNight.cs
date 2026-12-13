using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Am thanh nen theo ngay/dem: ban ngay phat du am luong, troi toi nho dan xuong (cho tan, NPC ve nha).
/// Co the them 1 bai "dem" (con trung, gio...) to dan len khi toi.
///
/// Tu gan vao nguon tieng cho (object ten chua "Market_Ambience" hoac clip ten chua "MarketAmbience")
/// khi vao map, khong can sua file scene. Map khac muon dung: gan tay component nay len AudioSource.
///
/// Am luong = am luong goc * thanh trong Cai dat * he so ngay/dem.
/// Script tu chinh am luong nen danh dau AudioChannelTag.ignoreSettings = true.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbienceDayNight : MonoBehaviour
{
    private static readonly string[] AutoObjectKeywords = { "market_ambience", "marketambience" };

    [Tooltip("Kenh am luong trong Cai dat dieu khien nguon nay")]
    [SerializeField] private AudioChannel channel = AudioChannel.Sfx;
    [Tooltip("Ti le am luong luc toi han (0 = tat han, 0.15 = con lac dac vai sap)")]
    [SerializeField, Range(0f, 1f)] private float nightLevel = 0.12f;
    [Tooltip("Bai phat ban dem (de trong = chi nho tieng ban ngay xuong)")]
    [SerializeField] private AudioClip nightClip;
    [SerializeField, Range(0f, 1f)] private float nightClipVolume = 0.5f;
    [Tooltip("Thoi gian (giay that) de am luong duoi kip khi gio nhay (ngu, load save)")]
    [SerializeField] private float smoothTime = 1.5f;

    private AudioSource daySource;
    private AudioSource nightSource;
    private float dayBaseVolume;
    private float nightFactor;
    private float nightFactorVelocity;
    private bool initialized;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachInScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachInScene(scene);

    private static void AttachInScene(Scene scene)
    {
        if (!scene.isLoaded)
            return;

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var source in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.GetComponent<AmbienceDayNight>() != null || !IsMarketAmbience(source))
                    continue;

                source.gameObject.AddComponent<AmbienceDayNight>();
            }
        }
    }

    private static bool IsMarketAmbience(AudioSource source)
    {
        string objectName = source.gameObject.name.ToLowerInvariant();
        string clipName = source.clip != null ? source.clip.name.ToLowerInvariant() : string.Empty;
        foreach (var keyword in AutoObjectKeywords)
        {
            if (objectName.Contains(keyword) || clipName.Contains(keyword))
                return true;
        }

        return false;
    }

    private void Awake()
    {
        daySource = GetComponent<AudioSource>();

        // Giu kenh da chon tren scene (vd tieng cho dang de kenh Hieu ung)
        var tag = GetComponent<AudioChannelTag>();
        if (tag != null)
            channel = tag.Channel;
        else
            tag = gameObject.AddComponent<AudioChannelTag>();
        tag.Configure(channel, true);

        // GameSettings co the da ghi nhan va nhan am luong luc vao scene -> lay lai am luong goc
        dayBaseVolume = GameSettings.ReleaseSource(daySource);
    }

    private void Start()
    {

        if (nightClip != null)
        {
            nightSource = gameObject.AddComponent<AudioSource>();
            nightSource.clip = nightClip;
            nightSource.loop = true;
            nightSource.playOnAwake = false;
            nightSource.spatialBlend = daySource.spatialBlend;
            nightSource.outputAudioMixerGroup = daySource.outputAudioMixerGroup;
            nightSource.volume = 0f;
        }

        nightFactor = CurrentNightFactor();
        initialized = true;
        Apply();
    }

    private void LateUpdate()
    {
        if (!initialized)
            return;

        nightFactor = Mathf.SmoothDamp(nightFactor, CurrentNightFactor(), ref nightFactorVelocity,
            smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        Apply();
    }

    private static float CurrentNightFactor()
    {
        var manager = DayNightManager.Instance;
        return manager != null ? Mathf.Clamp01(manager.NightFactor) : 0f;
    }

    /// <summary>He so am luong cua tieng ban ngay theo muc toi (public de test).</summary>
    public static float DayVolumeFactor(float night, float nightLevel)
    {
        return Mathf.Lerp(1f, nightLevel, Mathf.Clamp01(night));
    }

    private void Apply()
    {
        float settings = GameSettings.GetVolume(channel);
        daySource.volume = dayBaseVolume * settings * DayVolumeFactor(nightFactor, nightLevel);

        if (nightSource == null)
            return;

        nightSource.volume = nightClipVolume * settings * nightFactor;
        if (nightFactor > 0.01f && !nightSource.isPlaying)
            nightSource.Play();
        else if (nightFactor <= 0.01f && nightSource.isPlaying)
            nightSource.Stop();
    }
}
