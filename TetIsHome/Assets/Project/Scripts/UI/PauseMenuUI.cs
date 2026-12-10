using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu Tam dung phong cach Tet. Bam [Esc] (hoac Start tren tay cam) khi dang choi o map co Player,
/// hoac bam nut tam dung tron o goc tren phai (giu [Left Alt] de tha chuot ra roi bam).
/// Nut: Tiep tuc / Cai dat / Ve man hinh chinh / Thoat game (hai nut cuoi co hoi lai).
/// Tam dung: Time.timeScale = 0 va tat tieng game. Tien trinh duoc luu truoc khi roi map.
/// Tu tao khi chay, khong can prefab.
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    public static PauseMenuUI Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance.open;

    public const string TitleSceneName = "01_Intro";

    private static readonly Color Gold = new Color(1f, 0.84f, 0.42f, 1f);
    private static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    private static readonly Color ButtonRed = new Color(0.72f, 0.11f, 0.08f, 1f);

    // Nut HUD nam ben trai thanh Niem Tin: le 36 + icon nhiem vu 84 + 18 + thanh Niem Tin 330 + 18
    private const float HudRightOffset = 36f + 84f + 18f + 330f + 18f;
    private const float HudButtonSize = 72f;

    [SerializeField] private Font font;
    [SerializeField] private float fadeSeconds = 0.15f;

    private bool open;
    private bool settingsOpen;
    private int settingsClosedFrame = -1;
    private bool trackerDropdownWasOpen;
    private float previousTimeScale = 1f;
    private bool releasePending;
    private int releaseFrame = -1;
    private Action pendingConfirm;

    private CanvasGroup rootGroup;
    private CanvasGroup menuGroup;
    private CanvasGroup confirmGroup;
    private Text confirmText;
    private TitleMenuButton[] menuButtons;
    private TitleMenuButton[] confirmButtons;
    private Button resumeButton;
    private Button settingsButton;
    private Button confirmNoButton;
    private float rootTarget;

    private CanvasGroup hudGroup;
    private RectTransform hudButton;
    private bool hudHovered;
    private bool inGameplayScene;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindFirstObjectByType<PauseMenuUI>() != null)
            return;

        new GameObject("PauseMenuUI").AddComponent<PauseMenuUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildUI();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        if (open)
            Close(false);
        ReleaseGameplay();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (open)
            Close(false);
        ReleaseGameplay();

        if (mode != LoadSceneMode.Single)
            return;

        inGameplayScene = GameProgress.SceneHasPlayer(scene);
        if (inGameplayScene)
            EnsureEventSystem(); // de bam duoc nut tam dung
    }

    // ------------------------------------------------------------------ cap nhat

    private void Update()
    {
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, rootTarget, step);

        if (releasePending && Time.frameCount > releaseFrame)
            ReleaseGameplay();

        UpdateHudButton(step);

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        bool escPressed = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
        bool startPressed = gamepad != null && gamepad.startButton.wasPressedThisFrame;

        if (!open)
        {
            if ((escPressed || startPressed) && CanOpen())
                Open();
            return;
        }

        // Bang Cai dat dang mo (hoac vua dong bang Esc trong frame nay) tu xu ly phim Esc
        if (settingsOpen || Time.frameCount == settingsClosedFrame)
            return;

        if (escPressed || startPressed || (gamepad != null && gamepad.buttonEast.wasPressedThisFrame))
        {
            if (confirmGroup.interactable)
                HideConfirm();
            else
                Resume();
            return;
        }

        KeepSelection(keyboard);
    }

    private void LateUpdate()
    {
        // Esc dung de dong danh sach nhiem vu thi khong mo menu tam dung trong cung frame
        var tracker = QuestTrackerUI.Instance;
        trackerDropdownWasOpen = tracker != null && tracker.IsDropdownOpen;
    }

    /// <summary>Phim Esc: chi mo khi dang o map choi, khong co menu nao khac dang mo.</summary>
    private bool CanOpen()
    {
        return !trackerDropdownWasOpen && CanOpenFromButton();
    }

    /// <summary>Nut HUD: giong CanOpen nhung van mo duoc khi danh sach nhiem vu dang xo xuong.</summary>
    private bool CanOpenFromButton()
    {
        if (open || UIState.BlocksGameplayInput || SettingsUI.IsOpen || DialogueUI.IsOpen)
            return false;

        if (Time.timeScale <= 0f)
            return false;

        return GameProgress.SceneHasPlayer(SceneManager.GetActiveScene());
    }

    private void OnHudButtonClicked()
    {
        if (CanOpenFromButton())
            Open();
    }

    /// <summary>Nut tam dung chi hien khi dang choi (an khi mo tui do / hoi thoai / tam dung).</summary>
    private void UpdateHudButton(float step)
    {
        bool visible = inGameplayScene && !UIState.IsMenuOpen && !open;
        hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, visible ? 1f : 0f, step);
        hudGroup.blocksRaycasts = visible;
        hudGroup.interactable = visible;

        float scale = 1f + (hudHovered && visible ? 0.08f : 0f);
        float current = Mathf.MoveTowards(hudButton.localScale.x, scale, Time.unscaledDeltaTime * 1.5f);
        hudButton.localScale = new Vector3(current, current, 1f);
    }

    // ------------------------------------------------------------------ mo / dong

    public void Open()
    {
        if (open)
            return;

        open = true;
        UIState.OpenMenu();

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();

        rootTarget = 1f;
        rootGroup.blocksRaycasts = true;
        SetGroup(menuGroup, true);
        SetGroup(confirmGroup, false);
        pendingConfirm = null;

        for (int i = 0; i < menuButtons.Length; i++)
        {
            menuButtons[i].ResetEntrance();
            menuButtons[i].PlayEntrance(i * 0.06f);
        }

        EventSystem.current?.SetSelectedGameObject(resumeButton.gameObject);
    }

    /// <summary>Dong menu va choi tiep.</summary>
    public void Resume() => Close(true);

    /// <summary>
    /// deferRelease: tra quyen dieu khien o frame sau, de phim Space / Enter / click dung de bam
    /// "Tiep tuc" khong bi tinh them la nhay / danh trong cung frame.
    /// </summary>
    private void Close(bool deferRelease)
    {
        if (!open)
            return;

        open = false;
        settingsOpen = false;
        pendingConfirm = null;
        rootTarget = 0f;
        rootGroup.blocksRaycasts = false;
        SetGroup(menuGroup, false);
        SetGroup(confirmGroup, false);
        EventSystem.current?.SetSelectedGameObject(null);

        releasePending = true;
        releaseFrame = Time.frameCount;
        if (!deferRelease)
            ReleaseGameplay();
    }

    private void ReleaseGameplay()
    {
        if (!releasePending)
            return;

        releasePending = false;
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        AudioListener.pause = false;

        if (GameProgress.SceneHasPlayer(SceneManager.GetActiveScene()))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        UIState.CloseMenu();
    }

    // ------------------------------------------------------------------ nut

    private void OnResumeClicked()
    {
        if (open && !settingsOpen && !confirmGroup.interactable)
            Resume();
    }

    private void OnSettingsClicked()
    {
        if (!open || settingsOpen || confirmGroup.interactable)
            return;

        settingsOpen = true;
        SetGroup(menuGroup, false);
        // Bat lai tieng de nghe thu am luong khi chinh
        AudioListener.pause = false;
        SettingsUI.Open(font, OnSettingsClosed);
    }

    private void OnSettingsClosed()
    {
        settingsOpen = false;
        settingsClosedFrame = Time.frameCount;

        if (!open)
            return;

        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SetGroup(menuGroup, true);
        EventSystem.current?.SetSelectedGameObject(settingsButton.gameObject);
    }

    private void OnMainMenuClicked()
    {
        ShowConfirm("Về màn hình chính?\nTiến trình hiện tại sẽ được lưu lại.", GoToTitle);
    }

    private void OnQuitClicked()
    {
        ShowConfirm("Thoát game?\nTiến trình hiện tại sẽ được lưu lại.", QuitGame);
    }

    private void OnConfirmYes()
    {
        var action = pendingConfirm;
        pendingConfirm = null;
        action?.Invoke();
    }

    private void OnConfirmNo()
    {
        HideConfirm();
    }

    private void ShowConfirm(string message, Action onYes)
    {
        if (!open || settingsOpen || confirmGroup.interactable)
            return;

        pendingConfirm = onYes;
        confirmText.text = message;
        SetGroup(menuGroup, false);
        SetGroup(confirmGroup, true);

        foreach (var button in confirmButtons)
        {
            button.ResetEntrance();
            button.PlayEntrance(0f);
        }

        // Mac dinh chon "Huy" de tranh bam nham
        EventSystem.current?.SetSelectedGameObject(confirmNoButton.gameObject);
    }

    private void HideConfirm()
    {
        pendingConfirm = null;
        SetGroup(confirmGroup, false);
        SetGroup(menuGroup, true);
        EventSystem.current?.SetSelectedGameObject(resumeButton.gameObject);
    }

    // ------------------------------------------------------------------ luu / roi map

    /// <summary>Ghi vi tri Player va chi so truoc khi roi map (tui do / nhiem vu tu luu khi thay doi).</summary>
    private static void SaveProgress()
    {
        var player = GameProgress.FindPlayer(SceneManager.GetActiveScene());
        if (player != null && GameSession.Instance.Health > 0)
            GameProgress.RecordPlayer(player, true);

        GameSession.Instance.SaveToDisk();
    }

    private void GoToTitle()
    {
        SaveProgress();
        Close(false);

        // Ve man hinh tieu de: bo qua video intro, hien menu ngay
        IntroCutscenePlayer.SkipIntroOnce = true;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;

        if (Application.CanStreamedLevelBeLoaded(TitleSceneName))
        {
            LoadingScreen.Load(TitleSceneName);
        }
        else
        {
            string fallbackScene =
                System.IO.Path.GetFileNameWithoutExtension(
                    SceneUtility.GetScenePathByBuildIndex(0));

            LoadingScreen.Load(fallbackScene);
        }
    }

    private void QuitGame()
    {
        SaveProgress();
        AudioListener.pause = false;
        Time.timeScale = 1f;

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ tien ich

    private void KeepSelection(Keyboard keyboard)
    {
        if (keyboard == null || EventSystem.current == null || EventSystem.current.currentSelectedGameObject != null)
            return;

        if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame ||
            keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
        {
            var target = confirmGroup.interactable ? confirmNoButton : resumeButton;
            EventSystem.current.SetSelectedGameObject(target.gameObject);
        }
    }

    private static void SetGroup(CanvasGroup group, bool visible)
    {
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        esGO.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110; // tren tui do (60) / hoi thoai (55), duoi Cai dat (120)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = NewRect("Root", canvasGO.transform);
        Stretch(root);
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;
        rootGroup.blocksRaycasts = false;

        var dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.6f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        BuildMenu(root);
        BuildConfirm(root);
        BuildHudButton();
        inGameplayScene = GameProgress.SceneHasPlayer(SceneManager.GetActiveScene());
    }

    /// <summary>Nut tron do vien vang co bieu tuong tam dung, goc tren phai ben trai thanh Niem Tin.</summary>
    private void BuildHudButton()
    {
        var canvasGO = new GameObject("PauseButtonCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 52; // cung lop voi icon nhiem vu, duoi tui do (60)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var holder = NewRect("PauseHudButton", canvasGO.transform);
        holder.anchorMin = holder.anchorMax = new Vector2(1f, 1f);
        holder.pivot = new Vector2(1f, 1f);
        // Can giua theo chieu doc voi icon nhiem vu / thanh Niem Tin (cao 84)
        holder.anchoredPosition = new Vector2(-HudRightOffset, -36f - (84f - HudButtonSize) * 0.5f);
        holder.sizeDelta = new Vector2(HudButtonSize, HudButtonSize + 26f);
        hudGroup = holder.gameObject.AddComponent<CanvasGroup>();
        hudGroup.alpha = 0f;
        hudGroup.blocksRaycasts = false;

        var back = NewImage("Button", holder, TetUIIcons.Dot, ButtonRed);
        back.raycastTarget = true;
        hudButton = back.rectTransform;
        hudButton.anchorMin = hudButton.anchorMax = new Vector2(0.5f, 1f);
        hudButton.pivot = new Vector2(0.5f, 0.5f);
        hudButton.anchoredPosition = new Vector2(0f, -HudButtonSize * 0.5f);
        hudButton.sizeDelta = new Vector2(HudButtonSize, HudButtonSize);

        var ring = NewImage("Ring", hudButton, TetUISprites.Ring, Gold);
        Stretch(ring.rectTransform);

        var icon = NewImage("Icon", hudButton, TetUIIcons.Pause, Gold);
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        icon.rectTransform.sizeDelta = new Vector2(HudButtonSize * 0.5f, HudButtonSize * 0.5f);

        var key = NewText("KeyHint", holder, 18, Gold, TextAnchor.MiddleCenter);
        key.fontStyle = FontStyle.Bold;
        key.text = "[Esc]";
        var keyRect = key.rectTransform;
        keyRect.anchorMin = keyRect.anchorMax = new Vector2(0.5f, 0f);
        keyRect.pivot = new Vector2(0.5f, 0f);
        keyRect.anchoredPosition = Vector2.zero;
        keyRect.sizeDelta = new Vector2(HudButtonSize + 20f, 24f);

        var button = back.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        var colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(OnHudButtonClicked);

        var hover = back.gameObject.AddComponent<HoverNotifier>();
        hover.Changed = over => hudHovered = over;
    }

    private void BuildMenu(RectTransform root)
    {
        var menu = NewRect("Menu", root);
        Stretch(menu);
        menuGroup = menu.gameObject.AddComponent<CanvasGroup>();

        var panel = NewImage("Panel", menu, TetUISprites.Plaque, Color.white);
        panel.type = Image.Type.Sliced;
        var panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(620f, 640f);

        AddTitle(panelRect, "TẠM DỪNG", -62f);

        var column = NewRect("Buttons", panelRect);
        column.anchorMin = column.anchorMax = new Vector2(0.5f, 0.5f);
        column.pivot = new Vector2(0.5f, 0.5f);
        column.anchoredPosition = new Vector2(0f, -40f);

        const float spacing = 20f;
        const float height = 80f;
        var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var resume = TitleMenuButton.Create(column, "Tiếp tục", font, 36, height, OnResumeClicked);
        var settings = TitleMenuButton.Create(column, "Cài đặt", font, 32, height, OnSettingsClicked);
        settings.SetIcon(TetUIIcons.Gear, 32f);
        var mainMenu = TitleMenuButton.Create(column, "Về màn hình chính", font, 32, height, OnMainMenuClicked);
        var quit = TitleMenuButton.Create(column, "Thoát game", font, 32, height, OnQuitClicked);

        menuButtons = new[] { resume, settings, mainMenu, quit };
        resumeButton = resume.Button;
        settingsButton = settings.Button;
        column.sizeDelta = new Vector2(420f, menuButtons.Length * height + (menuButtons.Length - 1) * spacing);

        int n = menuButtons.Length;
        for (int i = 0; i < n; i++)
        {
            menuButtons[i].Button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = menuButtons[(i - 1 + n) % n].Button,
                selectOnDown = menuButtons[(i + 1) % n].Button
            };
        }

        var hint = NewText("Hint", panelRect, 22, new Color(1f, 0.9f, 0.7f, 0.75f), TextAnchor.MiddleCenter);
        hint.text = "<color=#FFD86B>[Esc]</color> Quay lại trò chơi";
        var hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0f, 0f);
        hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 34f);
        hintRect.sizeDelta = new Vector2(0f, 30f);
    }

    private void BuildConfirm(RectTransform root)
    {
        var confirm = NewRect("Confirm", root);
        Stretch(confirm);
        confirmGroup = confirm.gameObject.AddComponent<CanvasGroup>();
        SetGroup(confirmGroup, false);

        var panel = NewImage("Panel", confirm, TetUISprites.Plaque, Color.white);
        panel.type = Image.Type.Sliced;
        var panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(820f, 380f);

        var mai = NewImage("Mai", panelRect, TetUISprites.MaiFlower, Color.white);
        mai.rectTransform.anchorMin = mai.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        mai.rectTransform.sizeDelta = new Vector2(52f, 52f);
        mai.rectTransform.anchoredPosition = new Vector2(0f, -58f);

        confirmText = NewText("Message", panelRect, 32, Cream, TextAnchor.MiddleCenter);
        confirmText.lineSpacing = 1.15f;
        var textRect = confirmText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(60f, -230f);
        textRect.offsetMax = new Vector2(-60f, -96f);

        var row = NewRect("Buttons", panelRect);
        row.anchorMin = row.anchorMax = new Vector2(0.5f, 0f);
        row.pivot = new Vector2(0.5f, 0f);
        row.anchoredPosition = new Vector2(0f, 44f);
        row.sizeDelta = new Vector2(620f, 76f);

        var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 40f;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = true;
        rowLayout.childForceExpandHeight = true;

        var yes = TitleMenuButton.Create(row, "Đồng ý", font, 32, 76f, OnConfirmYes);
        var no = TitleMenuButton.Create(row, "Hủy", font, 32, 76f, OnConfirmNo);
        confirmButtons = new[] { yes, no };
        confirmNoButton = no.Button;

        yes.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = no.Button, selectOnRight = no.Button };
        no.Button.navigation = new Navigation
            { mode = Navigation.Mode.Explicit, selectOnLeft = yes.Button, selectOnRight = yes.Button };
    }

    private void AddTitle(RectTransform panel, string title, float y)
    {
        var text = NewText("Title", panel, 46, Gold, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        text.text = title;
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(0f, 60f);

        // Hai bong mai hai ben tieu de
        float half = text.preferredWidth * 0.5f + 40f;
        foreach (float side in new[] { -1f, 1f })
        {
            var mai = NewImage("Mai", panel, TetUISprites.MaiFlower, Color.white);
            mai.rectTransform.anchorMin = mai.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            mai.rectTransform.sizeDelta = new Vector2(40f, 40f);
            mai.rectTransform.anchoredPosition = new Vector2(side * half, y);
        }
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text NewText(string name, Transform parent, int size, Color color, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        var shadow = go.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
