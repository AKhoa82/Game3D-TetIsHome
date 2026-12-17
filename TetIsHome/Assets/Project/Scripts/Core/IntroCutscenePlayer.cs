using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Phat video intro. Khi intro chay xong hoac nguoi choi giu phim bo qua,
/// chuyen sang man hinh tieu de: nen la doan logo cuoi intro chay lap (anh dong)
/// cung cac nut Choi tiep (khi co du lieu luu) / Choi moi / Xem lai intro / Cai dat / Thoat.
/// Choi moi khi da co du lieu luu se hoi lai truoc khi xoa.
/// </summary>
[RequireComponent(typeof(VideoPlayer))]
[RequireComponent(typeof(AudioSource))]
public class IntroCutscenePlayer : MonoBehaviour
{
    private enum State { Intro, Title, Loading }

    /// <summary>
    /// Dat true truoc khi nap scene nay (vd nut "Ve man hinh chinh" trong menu Tam dung)
    /// de vao thang man hinh tieu de, khong chieu lai video intro. Tu tat sau khi dung.
    /// </summary>
    public static bool SkipIntroOnce;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SkipIntroOnce = false;
    }

    [Header("Video")]
    [SerializeField] private VideoClip introClip;
    [Tooltip("Video nen lap lai cua man hinh tieu de (doan logo cuoi intro)")]
    [SerializeField] private VideoClip titleLoopClip;
    [SerializeField] private Camera targetCamera;

    [Header("Am thanh man hinh tieu de (khong bat buoc)")]
    [SerializeField] private AudioClip titleMusic;
    [SerializeField, Range(0f, 1f)] private float titleMusicVolume = 0.6f;

    [Header("Scene tiep theo khi bam Choi")]
    [SerializeField] private string nextSceneName = "01_Opening";
    [Tooltip("De trong neu muon Player xuat hien o vi tri mac dinh cua scene")]
    [SerializeField] private string nextSpawnId = "";

    [Header("Bo qua intro")]
    [Tooltip("So giay phai giu phim de bo qua")]
    [SerializeField] private float holdToSkipSeconds = 1f;
    [SerializeField] private string skipHint = "Giữ SPACE để bỏ qua";

    [Header("Nut man hinh tieu de")]
    [Tooltip("Font cho chu tren nut va goi y bo qua (de trong = font mac dinh)")]
    [SerializeField] private Font buttonFont;
    [Tooltip("Chi hien khi da co du lieu luu")]
    [SerializeField] private string continueLabel = "Chơi tiếp";
    [SerializeField] private string newGameLabel = "Chơi mới";
    [SerializeField] private string replayLabel = "Xem lại intro";
    [SerializeField] private string settingsLabel = "Cài đặt";
    [SerializeField] private string aboutLabel = "Giới thiệu";
    [SerializeField] private string quitLabel = "Thoát";

    [Header("Hoi lai khi Choi moi ma da co du lieu luu")]
    [SerializeField, TextArea(2, 3)] private string newGameConfirmMessage =
        "Bắt đầu chơi mới?\nTúi đồ và tiến trình đã lưu sẽ bị xóa.";
    [SerializeField] private string cancelLabel = "Hủy";

    [Header("Nhap ten khi Choi moi")]
    [SerializeField] private string nameEntryTitle = "Nhập tên của bạn";
    [SerializeField] private string nameEntryPlaceholder = "Ví dụ: Minh";
    [SerializeField] private string nameEntryEmptyWarning = "Hãy nhập tên trước khi bắt đầu nhé!";
    [SerializeField] private string startLabel = "Bắt đầu";
    [SerializeField] private string backLabel = "Quay lại";

    [Header("Chuyen canh")]
    [SerializeField] private float crossfadeSeconds = 0.8f;
    [SerializeField] private float fadeOutSeconds = 0.8f;

    private VideoPlayer introPlayer;
    private AudioSource introAudio;
    private VideoPlayer loopPlayer;
    private AudioSource musicSource;

    private RenderTexture introTexture;
    private RenderTexture loopTexture;

    private RawImage loopImage;
    private CanvasGroup fadeGroup;
    private CanvasGroup hintGroup;
    private CanvasGroup menuGroup;
    private Image skipFill;
    private Button playButton;
    private Button newGameButton;
    private TitleMenuButton[] menuButtons;
    private bool hasSave;

    private CanvasGroup confirmGroup;
    private TitleMenuButton[] confirmButtons;
    private Button confirmCancelButton;
    private bool confirmOpen;

    private CanvasGroup nameGroup;
    private TitleMenuButton[] nameButtons;
    private InputField nameInput;
    private Text nameWarning;
    private bool nameOpen;

    private Font menuFont;
    private Button settingsButton;
    private bool settingsOpen;
    private TitleAboutUI aboutUI;
    private Button aboutButton;
    private bool AboutOpen => aboutUI != null && aboutUI.IsOpen;

    private State state = State.Intro;
    private float holdTimer;
    private float introVolume = 1f;
    private InputAction skipSpaceAction;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);

    // ------------------------------------------------------------------ setup

    private void Awake()
    {
        introPlayer = GetComponent<VideoPlayer>();
        introAudio = GetComponent<AudioSource>();

        if (targetCamera == null)
            targetCamera = Camera.main;

        introAudio.playOnAwake = false;
        introAudio.spatialBlend = 0f;
        introVolume = introAudio.volume;
        introAudio.volume = introVolume * MusicScale;

        introTexture = CreateVideoTexture(introClip, "IntroVideoTexture");
        SetupPlayer(introPlayer, introClip, introTexture, false);
        introPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        introPlayer.controlledAudioTrackCount = 1;
        introPlayer.EnableAudioTrack(0, true);
        introPlayer.SetTargetAudioSource(0, introAudio);
        introPlayer.loopPointReached += OnIntroFinished;
        introPlayer.errorReceived += OnVideoError;

        // Player thu hai cho video nen lap cua man hinh tieu de
        var loopGO = new GameObject("TitleLoopPlayer");
        loopGO.transform.SetParent(transform, false);
        loopPlayer = loopGO.AddComponent<VideoPlayer>();
        loopTexture = CreateVideoTexture(titleLoopClip, "TitleLoopTexture");
        SetupPlayer(loopPlayer, titleLoopClip, loopTexture, true);
        loopPlayer.audioOutputMode = VideoAudioOutputMode.None;
        loopPlayer.errorReceived += OnVideoError;

        musicSource = loopGO.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        // Chua keo nhac vao Inspector -> dung Resources/Audio/Menu/MenuMusic
        if (titleMusic == null)
            titleMusic = Resources.Load<AudioClip>("Audio/Menu/MenuMusic");
        musicSource.clip = titleMusic;

        // Am luong video intro va nhac menu do script nay tu chinh theo thanh "Nhac nen" trong Cai dat
        introAudio.gameObject.AddComponent<AudioChannelTag>().Configure(AudioChannel.Music, true);
        loopGO.AddComponent<AudioChannelTag>().Configure(AudioChannel.Music, true);
        GameSettings.AudioChanged += OnAudioSettingsChanged;

        EnsureEventSystem();
        BuildUI();
    }

    private void OnEnable()
    {
        if (skipSpaceAction == null)
            skipSpaceAction = new InputAction("SkipIntroSpace", InputActionType.Button, "<Keyboard>/space");

        skipSpaceAction.Enable();
    }

    private void OnDisable()
    {
        skipSpaceAction?.Disable();
    }

    private static float MusicScale => GameSettings.GetVolume(AudioChannel.Music);

    // Keo thanh "Nhac nen" trong Cai dat thi nghe thay ngay
    private void OnAudioSettingsChanged()
    {
        if (state == State.Intro)
            introAudio.volume = introVolume * MusicScale;
        else if (state == State.Title && musicSource.isPlaying)
            musicSource.volume = titleMusicVolume * MusicScale;
    }

    private void OnDestroy()
    {
        skipSpaceAction?.Dispose();
        GameSettings.AudioChanged -= OnAudioSettingsChanged;

        if (introPlayer != null)
        {
            introPlayer.loopPointReached -= OnIntroFinished;
            introPlayer.errorReceived -= OnVideoError;
        }

        if (loopPlayer != null)
            loopPlayer.errorReceived -= OnVideoError;

        ReleaseTexture(introTexture);
        ReleaseTexture(loopTexture);
    }

    private IEnumerator Start()
    {
        Cursor.visible = false;

        // Chuan bi san video nen de luc chuyen sang man hinh tieu de khong bi giat
        if (titleLoopClip != null)
            loopPlayer.Prepare();

        if (SkipIntroOnce)
        {
            SkipIntroOnce = false;
            ShowTitle();
            yield break;
        }

        if (introClip == null)
        {
            Debug.LogWarning("IntroCutscenePlayer: chua gan intro VideoClip, vao thang man hinh tieu de.");
            ShowTitle();
            yield break;
        }

        introPlayer.Prepare();

        while (!introPlayer.isPrepared && state == State.Intro)
            yield return null;

        if (state == State.Intro)
            introPlayer.Play();
    }

    private static void SetupPlayer(VideoPlayer player, VideoClip clip, RenderTexture target, bool loop)
    {
        player.playOnAwake = false;
        player.isLooping = loop;
        player.source = VideoSource.VideoClip;
        player.clip = clip;
        // Phat vao RenderTexture roi hien thi bang RawImage (on dinh voi URP)
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = target;
        player.aspectRatio = VideoAspectRatio.FitInside;
    }

    private static RenderTexture CreateVideoTexture(VideoClip clip, string textureName)
    {
        int width = clip != null ? (int)clip.width : 1280;
        int height = clip != null ? (int)clip.height : 720;
        var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
        texture.name = textureName;
        texture.Create();
        return texture;
    }

    private static void ReleaseTexture(RenderTexture texture)
    {
        if (texture == null)
            return;

        texture.Release();
        Destroy(texture);
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        var module = esGO.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }

    // ------------------------------------------------------------------ intro

    private void Update()
    {
        if (state == State.Intro)
        {
            UpdateSkip();
        }
        else if (state == State.Title && nameOpen)
        {
            UpdateNameEntry();
        }
        else if (state == State.Title && confirmOpen)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                HideNewGameConfirm(true);
        }
        else if (state == State.Title)
        {
            KeepMenuSelection();
        }
    }

    private void UpdateSkip()
    {
        if (IsSkipHeld())
            holdTimer += Time.unscaledDeltaTime;
        else
            holdTimer = Mathf.Max(0f, holdTimer - Time.unscaledDeltaTime * 2f);

        float progress = holdToSkipSeconds > 0f
            ? Mathf.Clamp01(holdTimer / holdToSkipSeconds)
            : 1f;

        skipFill.fillAmount = progress;
        hintGroup.alpha = Mathf.Lerp(0.45f, 1f, progress);

        if (progress >= 1f)
            ShowTitle();
    }

    private bool IsSkipHeld()
    {
        if (skipSpaceAction != null && skipSpaceAction.IsPressed())
            return true;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null &&
            (keyboard.spaceKey.isPressed ||
             keyboard.enterKey.isPressed ||
             keyboard.escapeKey.isPressed))
            return true;

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null &&
            (gamepad.buttonSouth.isPressed || gamepad.startButton.isPressed))
            return true;

        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.isPressed;
    }

    private void OnIntroFinished(VideoPlayer source)
    {
        ShowTitle();
    }

    private void OnVideoError(VideoPlayer source, string message)
    {
        Debug.LogError("IntroCutscenePlayer: loi phat video - " + message);

        if (source == introPlayer)
            ShowTitle();
    }

    // ------------------------------------------------------------ title screen

    private void ShowTitle()
    {
        if (state != State.Intro)
            return;

        state = State.Title;
        holdTimer = 0f;
        StopAllCoroutines();
        StartCoroutine(ShowTitleRoutine());
    }

    private IEnumerator ShowTitleRoutine()
    {
        hintGroup.alpha = 0f;
        skipFill.fillAmount = 0f;

        if (titleLoopClip != null)
        {
            if (!loopPlayer.isPrepared)
            {
                loopPlayer.Prepare();
                while (!loopPlayer.isPrepared)
                    yield return null;
            }

            loopPlayer.time = 0;
            loopPlayer.Play();

            // Doi khung hinh dau tien cua video nen roi moi crossfade
            yield return null;
            yield return null;
        }
        else
        {
            // Khong co video nen: dung lai o khung cuoi cua intro
            introPlayer.Pause();
        }

        if (titleMusic != null)
        {
            musicSource.volume = 0f;
            musicSource.Play();
        }

        float startIntroVolume = introAudio.volume;
        float t = 0f;
        while (t < crossfadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / crossfadeSeconds);

            if (titleLoopClip != null)
                loopImage.color = new Color(1f, 1f, 1f, k);

            introAudio.volume = Mathf.Lerp(startIntroVolume, 0f, k);
            musicSource.volume = titleMusicVolume * MusicScale * k;
            yield return null;
        }

        if (titleLoopClip != null)
        {
            loopImage.color = Color.white;
            introPlayer.Stop();
        }

        introAudio.volume = 0f;
        Cursor.visible = true;

        // Cac nut lan luot truot vao tu ben phai
        menuGroup.alpha = 1f;
        menuGroup.interactable = true;
        menuGroup.blocksRaycasts = true;
        for (int i = 0; i < menuButtons.Length; i++)
            menuButtons[i].PlayEntrance(i * 0.12f);

        yield return new WaitForSecondsRealtime(0.35f);

        if (!AboutOpen && !confirmOpen && !settingsOpen && !nameOpen)
            EventSystem.current?.SetSelectedGameObject(playButton.gameObject);
    }

    // Giu mot nut luon duoc chon de dieu khien bang ban phim / tay cam
    private void KeepMenuSelection()
    {
        if (!menuGroup.interactable || EventSystem.current == null)
            return;

        if (EventSystem.current.currentSelectedGameObject != null)
            return;

        Keyboard keyboard = Keyboard.current;
        bool navigated =
            (keyboard != null &&
             (keyboard.upArrowKey.wasPressedThisFrame ||
              keyboard.downArrowKey.wasPressedThisFrame ||
              keyboard.tabKey.wasPressedThisFrame)) ||
            (Gamepad.current != null && Gamepad.current.dpad.ReadValue() != Vector2.zero);

        if (navigated)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    // Choi tiep: vao lai map va vi tri luc dung choi (tui do, nhiem vu da tu nap tu file luu)
    private void OnContinueClicked()
    {
        if (state != State.Title || confirmOpen || settingsOpen || nameOpen || AboutOpen)
            return;

        // Nap lai dung map va vi tri luc dung choi
        string lastScene = GameProgress.PrepareContinue();
        bool canLoadLast = !string.IsNullOrEmpty(lastScene) && Application.CanStreamedLevelBeLoaded(lastScene);
        StartLoading(canLoadLast ? lastScene : nextSceneName, canLoadLast ? "" : nextSpawnId);
    }

    private void OnNewGameClicked()
    {
        if (state != State.Title || confirmOpen || settingsOpen || nameOpen || AboutOpen)
            return;

        if (hasSave)
            ShowNewGameConfirm();
        else
            ShowNameEntry();
    }

    private void OnConfirmNewGame()
    {
        if (!confirmOpen)
            return;

        HideNewGameConfirm(false);
        ShowNameEntry();
    }

    private void OnCancelNewGame()
    {
        if (confirmOpen)
            HideNewGameConfirm(true);
    }

    private void BeginNewGame(string playerName)
    {
        GameProgress.StartNewGame();
        // Luu ten sau khi xoa du lieu cu (StartNewGame xoa moi file luu)
        PlayerProfile.SetName(playerName);
        StartLoading(nextSceneName, nextSpawnId);
    }

    // ------------------------------------------------------------------ nhap ten

    private void ShowNameEntry()
    {
        nameOpen = true;
        menuGroup.interactable = false;

        nameGroup.alpha = 1f;
        nameGroup.interactable = true;
        nameGroup.blocksRaycasts = true;
        nameWarning.text = "";
        nameInput.text = PlayerProfile.HasName ? PlayerProfile.Name : "";

        for (int i = 0; i < nameButtons.Length; i++)
        {
            nameButtons[i].ResetEntrance();
            nameButtons[i].PlayEntrance(i * 0.08f);
        }

        // Dat con tro vao o nhap ten de go ngay
        EventSystem.current?.SetSelectedGameObject(nameInput.gameObject);
        nameInput.ActivateInputField();
    }

    private void HideNameEntry(bool backToMenu)
    {
        nameOpen = false;
        nameInput.DeactivateInputField();
        nameGroup.alpha = 0f;
        nameGroup.interactable = false;
        nameGroup.blocksRaycasts = false;
        foreach (var item in nameButtons)
            item.ResetEntrance();

        if (!backToMenu)
            return;

        menuGroup.interactable = true;
        EventSystem.current?.SetSelectedGameObject(newGameButton.gameObject);
    }

    private void UpdateNameEntry()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        // Enter trong o ten xu ly o onEndEdit (tranh trung voi Enter khi dang chon nut)
        if (keyboard.escapeKey.wasPressedThisFrame)
            HideNameEntry(true);
    }

    private void OnNameEndEdit(string _)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            OnStartWithName();
    }

    private void OnStartWithName()
    {
        if (!nameOpen)
            return;

        string playerName = PlayerProfile.Sanitize(nameInput.text);
        if (playerName.Length == 0)
        {
            nameWarning.text = nameEntryEmptyWarning;
            EventSystem.current?.SetSelectedGameObject(nameInput.gameObject);
            nameInput.ActivateInputField();
            return;
        }

        HideNameEntry(false);
        BeginNewGame(playerName);
    }

    private void OnNameBack()
    {
        if (nameOpen)
            HideNameEntry(true);
    }

    private void StartLoading(string sceneName, string spawnId)
    {
        state = State.Loading;
        menuGroup.interactable = false;
        StopAllCoroutines();
        StartCoroutine(LoadGameRoutine(sceneName, spawnId));
    }

    private void ShowNewGameConfirm()
    {
        confirmOpen = true;
        menuGroup.interactable = false;

        confirmGroup.alpha = 1f;
        confirmGroup.interactable = true;
        confirmGroup.blocksRaycasts = true;
        for (int i = 0; i < confirmButtons.Length; i++)
            confirmButtons[i].PlayEntrance(i * 0.08f);

        // Mac dinh chon "Huy" de tranh lo tay xoa du lieu
        EventSystem.current?.SetSelectedGameObject(confirmCancelButton.gameObject);
    }

    private void HideNewGameConfirm(bool backToMenu)
    {
        confirmOpen = false;
        confirmGroup.alpha = 0f;
        confirmGroup.interactable = false;
        confirmGroup.blocksRaycasts = false;
        foreach (var item in confirmButtons)
            item.ResetEntrance();

        if (!backToMenu)
            return;

        menuGroup.interactable = true;
        EventSystem.current?.SetSelectedGameObject(newGameButton.gameObject);
    }

    private void OnReplayClicked()
    {
        if (state != State.Title || introClip == null || AboutOpen)
            return;

        StopAllCoroutines();
        StartCoroutine(ReplayIntroRoutine());
    }

    private void OnSettingsClicked()
    {
        if (state != State.Title || confirmOpen || settingsOpen || nameOpen || AboutOpen)
            return;

        settingsOpen = true;
        menuGroup.interactable = false;
        SettingsUI.Open(menuFont, OnSettingsClosed);
    }

    private void OnSettingsClosed()
    {
        settingsOpen = false;

        if (state != State.Title)
            return;

        menuGroup.interactable = true;
        EventSystem.current?.SetSelectedGameObject(settingsButton.gameObject);
    }

    private void OnQuitClicked()
    {
        if (state != State.Title || AboutOpen)
            return;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnAboutClicked()
    {
        if (state != State.Title || confirmOpen || settingsOpen || nameOpen || AboutOpen) return;
        menuGroup.interactable = false; menuGroup.blocksRaycasts = false;
        aboutUI.Open();
    }
    private void OnAboutClosed()
    {
        if (state != State.Title) return;
        menuGroup.interactable = true; menuGroup.blocksRaycasts = true;
        EventSystem.current?.SetSelectedGameObject(aboutButton.gameObject);
    }

    private IEnumerator ReplayIntroRoutine()
    {
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        EventSystem.current?.SetSelectedGameObject(null);

        yield return Fade(0f, 1f, 0.4f, true);

        menuGroup.alpha = 0f;
        foreach (var item in menuButtons)
            item.ResetEntrance();
        loopPlayer.Stop();
        loopImage.color = new Color(1f, 1f, 1f, 0f);
        musicSource.Stop();

        introAudio.volume = introVolume * MusicScale;
        introPlayer.time = 0;
        introPlayer.Prepare();
        while (!introPlayer.isPrepared)
            yield return null;
        introPlayer.Play();

        Cursor.visible = false;
        hintGroup.alpha = 0.45f;
        state = State.Intro;

        yield return Fade(1f, 0f, 0.4f, false);
    }

    private IEnumerator LoadGameRoutine(string sceneName, string spawnId)
    {
        EventSystem.current?.SetSelectedGameObject(null);
        yield return Fade(0f, 1f, fadeOutSeconds, true);

        loopPlayer.Stop();
        introPlayer.Stop();

        if (string.IsNullOrEmpty(sceneName) ||
            !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError(
                "IntroCutscenePlayer: scene chua duoc them vao Build Settings: "
                + sceneName);
            yield break;
        }

        if (!string.IsNullOrEmpty(spawnId))
            GameSession.Instance.SetNextSpawn(spawnId);

        LoadingScreen.Load(sceneName);
    }

    // Mo den/sang man hinh; fadeAudio = giam dan nhac nen cung luc
    private IEnumerator Fade(float from, float to, float duration, bool fadeAudio)
    {
        float startMusic = musicSource.volume;
        float startIntro = introAudio.volume;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            fadeGroup.alpha = Mathf.Lerp(from, to, k);

            if (fadeAudio)
            {
                musicSource.volume = Mathf.Lerp(startMusic, 0f, k);
                introAudio.volume = Mathf.Lerp(startIntro, 0f, k);
            }

            yield return null;
        }

        fadeGroup.alpha = to;
    }

    // --------------------------------------------------------------------- UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("IntroCanvas");
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();

        Font font = buttonFont != null
            ? buttonFont
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        menuFont = font;

        // Nen den phia sau (vien den neu man hinh khac ti le 16:9)
        var bg = CreateImage("Background", canvasGO.transform, Color.black);
        Stretch(bg.rectTransform);

        CreateVideoImage("IntroVideo", canvasGO.transform, introTexture);
        loopImage = CreateVideoImage("TitleLoopVideo", canvasGO.transform, loopTexture);
        loopImage.color = new Color(1f, 1f, 1f, 0f);

        BuildMenu(canvasGO.transform, font);
        BuildNewGameConfirm(canvasGO.transform, font);
        BuildNameEntry(canvasGO.transform, font);
        aboutUI = TitleAboutUI.Create(canvasGO.transform, font, OnAboutClosed);
        BuildSkipHint(canvasGO.transform, font);

        // Lop den tren cung de mo den khi chuyen canh
        var fade = CreateImage("Fade", canvasGO.transform, Color.black);
        Stretch(fade.rectTransform);
        fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;
    }

    private RawImage CreateVideoImage(string objectName, Transform parent, RenderTexture texture)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        Stretch(go.GetComponent<RectTransform>());

        var raw = go.GetComponent<RawImage>();
        raw.texture = texture;
        raw.raycastTarget = false;

        var fitter = go.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)texture.width / texture.height;
        return raw;
    }

    // Cot nut o goc duoi ben phai, tranh che logo o giua va nhan vat ben trai
    private void BuildMenu(Transform parent, Font font)
    {
        var menuGO = new GameObject("TitleMenu", typeof(RectTransform));
        menuGO.transform.SetParent(parent, false);
        var menuRect = menuGO.GetComponent<RectTransform>();
        Stretch(menuRect);

        menuGroup = menuGO.AddComponent<CanvasGroup>();
        menuGroup.alpha = 0f;
        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;

        var column = new GameObject("Buttons", typeof(RectTransform));
        column.transform.SetParent(menuGO.transform, false);
        var columnRect = column.GetComponent<RectTransform>();
        columnRect.anchorMin = columnRect.anchorMax = new Vector2(1f, 0f);
        columnRect.pivot = new Vector2(1f, 0f);
        columnRect.anchoredPosition = new Vector2(-120f, 110f);

        const float spacing = 22f;
        var layout = column.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // Co du lieu luu: "Choi tiep" la nut chinh (to nhat), "Choi moi" xep ngay duoi
        hasSave = GameProgress.HasSave;
        var buttons = new System.Collections.Generic.List<TitleMenuButton>();
        float columnHeight = 0f;

        if (hasSave)
        {
            buttons.Add(TitleMenuButton.Create(column.transform, continueLabel, font, 46, 96f, OnContinueClicked));
            columnHeight += 96f;
        }

        float newGameHeight = hasSave ? 76f : 96f;
        var newGame = TitleMenuButton.Create(column.transform, newGameLabel, font, hasSave ? 34 : 46,
            newGameHeight, OnNewGameClicked);
        buttons.Add(newGame);
        newGameButton = newGame.Button;
        columnHeight += newGameHeight;

        buttons.Add(TitleMenuButton.Create(column.transform, replayLabel, font, 34, 76f, OnReplayClicked));

        var settings = TitleMenuButton.Create(column.transform, settingsLabel, font, 34, 76f, OnSettingsClicked);
        settings.SetIcon(TetUIIcons.Gear, 34f);
        settingsButton = settings.Button;
        buttons.Add(settings);

        var about = TitleMenuButton.Create(column.transform, aboutLabel, font, 34, 76f, OnAboutClicked);
        aboutButton = about.Button; buttons.Add(about);

        buttons.Add(TitleMenuButton.Create(column.transform, quitLabel, font, 34, 76f, OnQuitClicked));
        columnHeight += 76f * 4f + spacing * (buttons.Count - 1);

        columnRect.sizeDelta = new Vector2(380f, columnHeight);
        menuButtons = buttons.ToArray();
        playButton = menuButtons[0].Button;

        // Dieu huong len/xuong giua cac nut (vong tron)
        for (int i = 0; i < menuButtons.Length; i++)
        {
            int n = menuButtons.Length;
            SetVerticalNavigation(menuButtons[i].Button,
                menuButtons[(i - 1 + n) % n].Button,
                menuButtons[(i + 1) % n].Button);
        }
    }

    // Hop thoai hoi lai truoc khi xoa du lieu luu de choi moi
    private void BuildNewGameConfirm(Transform parent, Font font)
    {
        var root = new GameObject("NewGameConfirm", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        Stretch(root.GetComponent<RectTransform>());

        confirmGroup = root.AddComponent<CanvasGroup>();
        confirmGroup.alpha = 0f;
        confirmGroup.interactable = false;
        confirmGroup.blocksRaycasts = false;

        var dim = CreateImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.6f));
        dim.raycastTarget = true;
        Stretch(dim.rectTransform);

        var panel = CreateImage("Panel", root.transform, new Color(0.05f, 0.03f, 0.02f, 0.92f));
        var panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(820f, 340f);

        var mai = CreateImage("Mai", panel.transform, Color.white);
        mai.sprite = TetUISprites.MaiFlower;
        mai.rectTransform.anchorMin = mai.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        mai.rectTransform.sizeDelta = new Vector2(56f, 56f);
        mai.rectTransform.anchoredPosition = new Vector2(0f, -46f);

        var textGO = new GameObject("Message", typeof(RectTransform), typeof(Text));
        textGO.transform.SetParent(panel.transform, false);
        var textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(48f, -200f);
        textRect.offsetMax = new Vector2(-48f, -84f);

        var text = textGO.GetComponent<Text>();
        text.font = font;
        text.fontSize = 32;
        text.lineSpacing = 1.15f;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.text = newGameConfirmMessage;
        text.raycastTarget = false;
        var shadow = textGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        var row = new GameObject("Buttons", typeof(RectTransform));
        row.transform.SetParent(panel.transform, false);
        var rowRect = row.GetComponent<RectTransform>();
        rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 0f);
        rowRect.pivot = new Vector2(0.5f, 0f);
        rowRect.anchoredPosition = new Vector2(0f, 36f);
        rowRect.sizeDelta = new Vector2(620f, 76f);

        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 40f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;

        var yes = TitleMenuButton.Create(row.transform, newGameLabel, font, 32, 76f, OnConfirmNewGame);
        var no = TitleMenuButton.Create(row.transform, cancelLabel, font, 32, 76f, OnCancelNewGame);
        confirmButtons = new[] { yes, no };
        confirmCancelButton = no.Button;

        yes.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = no.Button, selectOnRight = no.Button };
        no.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = yes.Button, selectOnRight = yes.Button };
    }

    // Bang nhap ten nhan vat khi Choi moi
    private void BuildNameEntry(Transform parent, Font font)
    {
        var root = new GameObject("NameEntry", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        Stretch(root.GetComponent<RectTransform>());

        nameGroup = root.AddComponent<CanvasGroup>();
        nameGroup.alpha = 0f;
        nameGroup.interactable = false;
        nameGroup.blocksRaycasts = false;

        var dim = CreateImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.6f));
        dim.raycastTarget = true;
        Stretch(dim.rectTransform);

        var panel = CreateImage("Panel", root.transform, Color.white);
        panel.sprite = TetUISprites.Plaque;
        panel.type = Image.Type.Sliced;
        var panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(820f, 440f);

        var mai = CreateImage("Mai", panel.transform, Color.white);
        mai.sprite = TetUISprites.MaiFlower;
        mai.rectTransform.anchorMin = mai.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        mai.rectTransform.sizeDelta = new Vector2(52f, 52f);
        mai.rectTransform.anchoredPosition = new Vector2(0f, -56f);

        var title = CreateUIText("Title", panel.transform, font, 38, new Color(1f, 0.85f, 0.42f, 1f));
        title.fontStyle = FontStyle.Bold;
        title.text = nameEntryTitle;
        PlaceTop(title.rectTransform, -92f, 52f, 48f);

        // O nhap ten: nen do sam, vien vang, chu kem
        var field = CreateImage("NameField", panel.transform, new Color(0.30f, 0.04f, 0.03f, 1f));
        field.sprite = TetUIIcons.RoundRect;
        field.type = Image.Type.Sliced;
        field.raycastTarget = true;
        var fieldRect = field.rectTransform;
        fieldRect.anchorMin = fieldRect.anchorMax = new Vector2(0.5f, 1f);
        fieldRect.pivot = new Vector2(0.5f, 1f);
        fieldRect.anchoredPosition = new Vector2(0f, -160f);
        fieldRect.sizeDelta = new Vector2(560f, 76f);

        var fieldOutline = CreateImage("Outline", field.transform, new Color(1f, 0.85f, 0.42f, 0.9f));
        fieldOutline.sprite = TetUIIcons.RoundRectOutline;
        fieldOutline.type = Image.Type.Sliced;
        Stretch(fieldOutline.rectTransform);

        var placeholder = CreateUIText("Placeholder", field.transform, font, 32, new Color(1f, 0.95f, 0.84f, 0.4f));
        placeholder.fontStyle = FontStyle.Italic;
        placeholder.text = nameEntryPlaceholder;
        StretchInset(placeholder.rectTransform, 24f);

        var inputText = CreateUIText("Text", field.transform, font, 34, new Color(1f, 0.95f, 0.84f, 1f));
        inputText.supportRichText = false;
        StretchInset(inputText.rectTransform, 24f);

        nameInput = field.gameObject.AddComponent<InputField>();
        nameInput.targetGraphic = field;
        nameInput.textComponent = inputText;
        nameInput.placeholder = placeholder;
        nameInput.characterLimit = PlayerProfile.MaxNameLength;
        nameInput.lineType = InputField.LineType.SingleLine;
        nameInput.caretColor = new Color(1f, 0.85f, 0.42f, 1f);
        nameInput.caretWidth = 3;
        nameInput.selectionColor = new Color(1f, 0.85f, 0.42f, 0.35f);
        nameInput.onValueChanged.AddListener(_ => nameWarning.text = "");
        nameInput.onEndEdit.AddListener(OnNameEndEdit);
        var colors = nameInput.colors;
        colors.normalColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        nameInput.colors = colors;

        nameWarning = CreateUIText("Warning", panel.transform, font, 24, new Color(1f, 0.62f, 0.5f, 1f));
        PlaceTop(nameWarning.rectTransform, -244f, 32f, 48f);

        var row = new GameObject("Buttons", typeof(RectTransform));
        row.transform.SetParent(panel.transform, false);
        var rowRect = row.GetComponent<RectTransform>();
        rowRect.anchorMin = rowRect.anchorMax = new Vector2(0.5f, 0f);
        rowRect.pivot = new Vector2(0.5f, 0f);
        rowRect.anchoredPosition = new Vector2(0f, 40f);
        rowRect.sizeDelta = new Vector2(620f, 76f);

        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 40f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;

        var start = TitleMenuButton.Create(row.transform, startLabel, font, 32, 76f, OnStartWithName);
        var back = TitleMenuButton.Create(row.transform, backLabel, font, 32, 76f, OnNameBack);
        nameButtons = new[] { start, back };

        start.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = back.Button, selectOnRight = back.Button, selectOnUp = nameInput };
        back.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = start.Button, selectOnRight = start.Button, selectOnUp = nameInput };
        nameInput.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = start.Button };
    }

    private static Text CreateUIText(string objectName, Transform parent, Font font, int size, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    /// <summary>Dai ngang trong panel, cach mep tren 'top', cao 'height', le trai/phai 'inset'.</summary>
    private static void PlaceTop(RectTransform rect, float top, float height, float inset)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(inset, top - height);
        rect.offsetMax = new Vector2(-inset, top);
    }

    private static void StretchInset(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, 0f);
        rect.offsetMax = new Vector2(-inset, 0f);
    }

    private static void SetVerticalNavigation(Button button, Button up, Button down)
    {
        var nav = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = up,
            selectOnDown = down
        };
        button.navigation = nav;
    }

    // Goi y "Giu SPACE de bo qua" + vong tien trinh o goc duoi ben phai
    private void BuildSkipHint(Transform parent, Font font)
    {
        var hintGO = new GameObject("SkipHint", typeof(RectTransform));
        hintGO.transform.SetParent(parent, false);
        var hintRect = hintGO.GetComponent<RectTransform>();
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-48f, 40f);
        hintRect.sizeDelta = new Vector2(420f, 48f);
        hintGroup = hintGO.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0.45f;
        hintGroup.blocksRaycasts = false;
        hintGroup.interactable = false;

        Sprite ring = TetUISprites.Ring;

        var ringBg = CreateImage("RingBackground", hintGO.transform, new Color(1f, 1f, 1f, 0.25f));
        ringBg.sprite = ring;
        PlaceRing(ringBg.rectTransform);

        skipFill = CreateImage("RingFill", hintGO.transform, Gold);
        skipFill.sprite = ring;
        skipFill.type = Image.Type.Filled;
        skipFill.fillMethod = Image.FillMethod.Radial360;
        skipFill.fillOrigin = (int)Image.Origin360.Top;
        skipFill.fillAmount = 0f;
        PlaceRing(skipFill.rectTransform);

        var textGO = new GameObject("Text", typeof(RectTransform), typeof(Text));
        textGO.transform.SetParent(hintGO.transform, false);
        var textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = new Vector2(-60f, 0f);

        var text = textGO.GetComponent<Text>();
        text.font = font;
        text.fontSize = 30;
        text.alignment = TextAnchor.MiddleRight;
        text.color = Color.white;
        text.text = skipHint;
        text.raycastTarget = false;

        var shadow = textGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);
    }

    private static Image CreateImage(string objectName, Transform parent, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void PlaceRing(RectTransform rect)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(44f, 44f);
    }
}
