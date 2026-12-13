using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public enum AudioChannel
{
    Music,
    Sfx,
    Voice
}

/// <summary>Cac thiet lap nguoi choi chon trong bang Cai dat.</summary>
[Serializable]
public class SettingsData
{
    public int version = 1;

    [Header("Am thanh (0..1)")]
    public float masterVolume = 0.8f;
    public float musicVolume = 0.7f;
    public float sfxVolume = 0.85f;
    public float voiceVolume = 0.75f;

    [Header("Do hoa")]
    [Tooltip("0 = do phan giai goc cua man hinh")]
    public int resolutionWidth;
    public int resolutionHeight;
    public FullScreenMode displayMode = FullScreenMode.FullScreenWindow;
    [Tooltip("-1 = muc chat luong mac dinh cua project")]
    public int qualityLevel = -1;
    public bool shadows = true;
    public bool antiAliasing = true;
    public bool postProcessing = true;

    [Header("Dieu khien")]
    [Tooltip("He so nhan voi do nhay chuot goc cua camera")]
    public float mouseSensitivity = 1f;
    public bool invertY;

    public const float MinSensitivity = 0.1f;
    public const float MaxSensitivity = 3f;

    public SettingsData Clone() => (SettingsData)MemberwiseClone();

    public void Clamp()
    {
        masterVolume = Mathf.Clamp01(masterVolume);
        musicVolume = Mathf.Clamp01(musicVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);
        voiceVolume = Mathf.Clamp01(voiceVolume);
        mouseSensitivity = Mathf.Clamp(mouseSensitivity, MinSensitivity, MaxSensitivity);
        resolutionWidth = Mathf.Max(0, resolutionWidth);
        resolutionHeight = Mathf.Max(0, resolutionHeight);

        if (displayMode != FullScreenMode.ExclusiveFullScreen &&
            displayMode != FullScreenMode.FullScreenWindow &&
            displayMode != FullScreenMode.Windowed)
            displayMode = FullScreenMode.FullScreenWindow;
    }

    public float GetVolume(AudioChannel channel)
    {
        switch (channel)
        {
            case AudioChannel.Music: return musicVolume;
            case AudioChannel.Voice: return voiceVolume;
            default: return sfxVolume;
        }
    }
}

/// <summary>
/// Doc / luu / ap dung cai dat. Luu bang PlayerPrefs (rieng voi file save van choi,
/// nen "Choi moi" khong xoa cai dat).
///
/// Am thanh: Am luong tong = AudioListener.volume. Nhac nen / Hieu ung / Giong noi nhan vao
/// tung AudioSource trong Scene (mac dinh la Hieu ung; gan AudioChannelTag de doi kenh).
/// Do hoa: bong do bat/tat tren tung Light, khu rang cua + hau ky tren tung Camera,
/// nen khong sua file URP Asset cua project.
/// </summary>
public static class GameSettings
{
    public const string PrefsKey = "TetIsHome.Settings";

    private static SettingsData current;
    private static SettingsData audioPreview;
    private static int defaultQualityLevel = -1;

    // Gia tri goc cua tung doi tuong trong Scene, de bat lai dung nhu cu
    private static readonly Dictionary<AudioSource, float> baseVolumes = new Dictionary<AudioSource, float>();
    private static readonly Dictionary<Light, LightShadows> baseShadows = new Dictionary<Light, LightShadows>();
    private static readonly Dictionary<UniversalAdditionalCameraData, (bool post, AntialiasingMode aa)> baseCameras =
        new Dictionary<UniversalAdditionalCameraData, (bool, AntialiasingMode)>();

    /// <summary>Am thanh thay doi (ap dung hoac nghe thu). Nhac nen tu quan ly am luong thi nghe su kien nay.</summary>
    public static event Action AudioChanged;

    /// <summary>Cai dat vua duoc ap dung.</summary>
    public static event Action Applied;

    public static SettingsData Current
    {
        get
        {
            if (current == null)
                current = Load();
            return current;
        }
    }

    public static float MouseSensitivity => Current.mouseSensitivity;
    public static bool InvertY => Current.invertY;

    // ------------------------------------------------------------------ khoi dong

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        current = null;
        audioPreview = null;
        defaultQualityLevel = -1;
        baseVolumes.Clear();
        baseShadows.Clear();
        baseCameras.Clear();
        AudioChanged = null;
        Applied = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        defaultQualityLevel = QualitySettings.GetQualityLevel();
        current = Load();
        ApplyQuality(current);
        ApplyDisplay(current);
        AudioListener.volume = current.masterVolume;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplySceneObjects();
    }

    // ------------------------------------------------------------------ doc / luu

    /// <summary>Gia tri mac dinh (nut "Mac dinh").</summary>
    public static SettingsData Defaults()
    {
        return new SettingsData { qualityLevel = defaultQualityLevel };
    }

    public static SettingsData Load()
    {
        SettingsData data = null;

        if (PlayerPrefs.HasKey(PrefsKey))
        {
            try
            {
                data = JsonUtility.FromJson<SettingsData>(PlayerPrefs.GetString(PrefsKey));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Cai dat da luu bi hong, dung mac dinh: " + e.Message);
            }
        }

        data ??= Defaults();
        data.Clamp();
        return data;
    }

    private static void Save(SettingsData data)
    {
        PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ ap dung

    /// <summary>Ap dung va luu cai dat (nut "Ap dung").</summary>
    public static void Apply(SettingsData data)
    {
        current = data.Clone();
        current.Clamp();
        audioPreview = null;
        Save(current);

        ApplyQuality(current);
        ApplyDisplay(current);
        ApplyAudio();
        ApplySceneObjects();
        Applied?.Invoke();
    }

    /// <summary>
    /// Nghe thu am luong khi keo thanh truot ma chua bam Ap dung.
    /// Truyen null de tro lai cai dat dang dung (nut "Huy").
    /// </summary>
    public static void PreviewAudio(SettingsData data)
    {
        audioPreview = data?.Clone();
        ApplyAudio();
    }

    /// <summary>Am luong hien tai cua mot kenh (tinh ca luc dang nghe thu).</summary>
    public static float GetVolume(AudioChannel channel)
    {
        return (audioPreview ?? Current).GetVolume(channel);
    }

    /// <summary>
    /// Script khac nhan quyen chinh am luong cua nguon nay: bo khoi danh sach GameSettings quan ly
    /// va tra ve am luong goc (truoc khi nhan thanh Cai dat). Nho gan AudioChannelTag.ignoreSettings.
    /// </summary>
    public static float ReleaseSource(AudioSource source)
    {
        if (source == null)
            return 0f;
        if (baseVolumes.TryGetValue(source, out float baseVolume))
        {
            baseVolumes.Remove(source);
            return baseVolume;
        }

        return source.volume;
    }

    private static void ApplyAudio()
    {
        var data = audioPreview ?? Current;
        AudioListener.volume = data.masterVolume;

        RemoveDestroyed(baseVolumes);
        foreach (var pair in baseVolumes)
            pair.Key.volume = pair.Value * data.GetVolume(ChannelOf(pair.Key));

        AudioChanged?.Invoke();
    }

    private static void ApplyQuality(SettingsData data)
    {
        int count = QualitySettings.names.Length;
        if (data.qualityLevel < 0 || data.qualityLevel >= count)
            return;

        if (QualitySettings.GetQualityLevel() != data.qualityLevel)
            QualitySettings.SetQualityLevel(data.qualityLevel, true);
    }

    private static void ApplyDisplay(SettingsData data)
    {
        // Trong Editor cua so Game khong doi duoc do phan giai that
        if (Application.isEditor)
            return;

        Resolution native = Screen.currentResolution;
        int width = data.resolutionWidth > 0 ? data.resolutionWidth : native.width;
        int height = data.resolutionHeight > 0 ? data.resolutionHeight : native.height;

        if (Screen.width != width || Screen.height != height || Screen.fullScreenMode != data.displayMode)
            Screen.SetResolution(width, height, data.displayMode);
    }

    /// <summary>Ap dung len Camera, Light, AudioSource dang co trong cac Scene.</summary>
    public static void ApplySceneObjects()
    {
        var data = Current;

        RemoveDestroyed(baseShadows);
        foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!baseShadows.TryGetValue(light, out var original))
                baseShadows[light] = original = light.shadows;

            light.shadows = data.shadows ? original : LightShadows.None;
        }

        RemoveDestroyed(baseCameras);
        foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var extra = camera.GetComponent<UniversalAdditionalCameraData>();
            if (extra == null)
                continue;

            if (!baseCameras.TryGetValue(extra, out var original))
                baseCameras[extra] = original = (extra.renderPostProcessing, extra.antialiasing);

            // Camera von tat hau ky (vd camera intro) thi giu nguyen tat
            extra.renderPostProcessing = original.post && data.postProcessing;
            extra.antialiasing = !data.antiAliasing
                ? AntialiasingMode.None
                : original.aa != AntialiasingMode.None ? original.aa : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        foreach (var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (baseVolumes.ContainsKey(source))
                continue;

            var tag = source.GetComponent<AudioChannelTag>();
            if (tag != null && tag.IgnoreSettings)
                continue;

            baseVolumes[source] = source.volume;
        }

        ApplyAudio();
    }

    private static AudioChannel ChannelOf(AudioSource source)
    {
        var tag = source.GetComponent<AudioChannelTag>();
        return tag != null ? tag.Channel : AudioChannel.Sfx;
    }

    private static void RemoveDestroyed<TKey, TValue>(Dictionary<TKey, TValue> map) where TKey : UnityEngine.Object
    {
        List<TKey> dead = null;
        foreach (var key in map.Keys)
        {
            if (key == null)
                (dead ??= new List<TKey>()).Add(key);
        }

        if (dead == null)
            return;

        foreach (var key in dead)
            map.Remove(key);
    }

    // ------------------------------------------------------------------ danh sach lua chon

    public static List<Vector2Int> AvailableResolutions()
    {
        var list = new List<Vector2Int>();

        foreach (var r in Screen.resolutions)
        {
            var size = new Vector2Int(r.width, r.height);
            if (size.x >= 1024 && !list.Contains(size))
                list.Add(size);
        }

        var native = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
        if (!list.Contains(native))
            list.Add(native);

        // Lon nhat truoc, giu toi da 8 muc cho gon
        list.Sort((a, b) => (b.x * b.y).CompareTo(a.x * a.y));
        if (list.Count > 8)
            list.RemoveRange(8, list.Count - 8);
        return list;
    }

    public static string ResolutionLabel(Vector2Int size)
    {
        int g = Gcd(size.x, size.y);
        int ax = size.x / g;
        int ay = size.y / g;
        string aspect = ax == 8 && ay == 5 ? "16:10" : ax + ":" + ay;
        return size.x + " x " + size.y + " (" + aspect + ")";
    }

    public static string QualityLabel(int level)
    {
        string[] names = QualitySettings.names;
        if (level < 0 || level >= names.Length)
            return "Mặc định";

        switch (names[level].ToLowerInvariant())
        {
            case "mobile":
            case "low":
            case "performant": return "Thấp";
            case "medium":
            case "balanced": return "Trung bình";
            case "pc":
            case "high":
            case "high fidelity": return "Cao";
            case "very high":
            case "ultra": return "Rất cao";
            default: return names[level];
        }
    }

    public static string DisplayModeLabel(FullScreenMode mode)
    {
        switch (mode)
        {
            case FullScreenMode.ExclusiveFullScreen: return "Toàn màn hình (độc quyền)";
            case FullScreenMode.Windowed: return "Cửa sổ";
            default: return "Toàn màn hình";
        }
    }

    public static readonly FullScreenMode[] DisplayModes =
    {
        FullScreenMode.FullScreenWindow,
        FullScreenMode.ExclusiveFullScreen,
        FullScreenMode.Windowed
    };

    private static int Gcd(int a, int b)
    {
        while (b != 0)
        {
            int t = a % b;
            a = b;
            b = t;
        }

        return Mathf.Max(1, a);
    }
}
