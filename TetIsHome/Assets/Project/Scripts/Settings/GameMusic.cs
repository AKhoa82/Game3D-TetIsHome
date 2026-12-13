using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Nhac nen khi choi: dung bai nhac menu (Resources/Audio/Menu/MenuMusic), bat nho.
/// - Im trong luc chuyen man (LoadingScreen), vao map moi thi phat tiep tu cho dang do.
/// - Tat dan o man menu (01_Intro co nhac rieng) va man ket thuc (07_Ending / khi EndingSequence bat dau).
/// - Theo thanh Nhac nen trong Cai dat. Van nghe nho khi mo menu Pause.
/// Khong can sua scene: tu tao luc chay game.
/// </summary>
public class GameMusic : MonoBehaviour
{
    private const string ClipPath = "Audio/Menu/MenuMusic";
    // Am luong goc (nhac menu la 0.6): de nghe ro tieng chan, tieng cho, tieng thong bao
    private const float GameplayVolume = 0.22f;
    private const float FadeInSeconds = 3f;
    private const float FadeOutSeconds = 1.5f;
    // Bat dau chuyen man: tat nhanh de man loading yen lang
    private const float LoadingFadeOutSeconds = 0.6f;

    // Scene co nhac rieng
    private static readonly string[] SilentScenes = { "01_Intro", "07_Ending" };

    private static GameMusic instance;

    private AudioSource source;
    private float level;
    private Coroutine fade;
    private bool wantPlaying;
    private bool sceneAllows;
    private bool endingActive;
    private bool paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var clip = Resources.Load<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogWarning("[GameMusic] Thieu Resources/" + ClipPath + " -> choi khong nhac nen");
            return;
        }

        var go = new GameObject("GameMusic");
        DontDestroyOnLoad(go);
        // GameSettings khong quan nguon nay: script tu nhan thanh Nhac nen
        go.AddComponent<AudioChannelTag>().Configure(AudioChannel.Music, true);
        instance = go.AddComponent<GameMusic>();
        instance.source = go.GetComponent<AudioSource>();
        instance.source.clip = clip;
        instance.source.loop = true;
        instance.source.playOnAwake = false;
        instance.source.spatialBlend = 0f;
        instance.source.ignoreListenerPause = true;
        instance.source.volume = 0f;

        instance.OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    /// <summary>Scene nay co phat nhac nen khong (public de test).</summary>
    public static bool PlaysIn(string sceneName)
    {
        return System.Array.IndexOf(SilentScenes, sceneName) < 0;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        GameSettings.AudioChanged += Apply;
        EndingSequence.OnSequenceStarted += OnEndingStarted;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        GameSettings.AudioChanged -= Apply;
        EndingSequence.OnSequenceStarted -= OnEndingStarted;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive || source == null)
            return;
        sceneAllows = PlaysIn(scene.name);
        endingActive = false;
        Refresh();
    }

    // Ket thuc chay ngay tren map choi (overlay) -> nhuong cho nhac ket thuc
    private void OnEndingStarted(EndingType _)
    {
        endingActive = true;
        Refresh();
    }

    private void Update() => Refresh();

    /// <summary>Co phat nhac nen luc nay khong (public de test).</summary>
    public static bool ShouldPlay(bool sceneAllows, bool loading, bool endingActive)
    {
        return sceneAllows && !loading && !endingActive;
    }

    private void Refresh()
    {
        if (source == null)
            return;

        bool loading = LoadingScreen.IsLoading;
        bool play = ShouldPlay(sceneAllows, loading, endingActive);
        if (play == wantPlaying)
            return;
        wantPlaying = play;

        if (play)
        {
            if (paused)
                source.UnPause();
            else if (!source.isPlaying)
                source.Play();
            paused = false;
            FadeTo(1f, FadeInSeconds);
        }
        else
        {
            FadeTo(0f, loading ? LoadingFadeOutSeconds : FadeOutSeconds);
        }
    }

    private void FadeTo(float target, float seconds)
    {
        if (fade != null)
            StopCoroutine(fade);
        fade = StartCoroutine(FadeRoutine(target, seconds));
    }

    private IEnumerator FadeRoutine(float target, float seconds)
    {
        float from = level;
        float t = 0f;
        while (t < seconds)
        {
            t += Time.unscaledDeltaTime;
            level = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / seconds));
            Apply();
            yield return null;
        }

        level = target;
        Apply();
        fade = null;
        // Im thi tam dung (khong tat han): vao map sau phat tiep tu cho dang do
        if (level <= 0f && source.isPlaying)
        {
            source.Pause();
            paused = true;
        }
    }

    private void Apply()
    {
        if (source != null)
            source.volume = GameplayVolume * level * GameSettings.GetVolume(AudioChannel.Music);
    }
}
