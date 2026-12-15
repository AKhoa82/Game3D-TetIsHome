using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Mot lua chon trong hoi thoai.
/// trustDelta: cong/tru Niem Tin cua lang khi chon.
/// eventId: bao QuestManager (ObjectiveType.Custom) va su kien DialogueUI.DialogueEvent.
/// itemId: vat pham trao cho nguoi choi khi chon (vd chu ong do viet), de trong = khong trao.
/// reply: cau thoai NPC dap lai sau khi chon.
/// </summary>
[Serializable]
public class DialogueChoice
{
    public string text;
    public int trustDelta;
    public string eventId;
    public string itemId;
    public List<GuideLine> reply = new List<GuideLine>();
    [Tooltip("Niem Tin chi tinh 1 lan cho moi key (de trong = theo noi dung lua chon). Vd: help:ba")]
    public string trustKey;
    [Tooltip("Ly do hien trong lich su Niem Tin (de trong = 'Hoi thoai: ...')")]
    public string trustReason;
    // Runtime-only action for transactional choices; never serialized into NPC assets.
    [NonSerialized] public Action onSelected;

    public DialogueChoice() { }

    public DialogueChoice(string text, int trustDelta = 0, string eventId = "", params GuideLine[] reply)
    {
        this.text = text;
        this.trustDelta = trustDelta;
        this.eventId = eventId;
        this.reply = new List<GuideLine>(reply);
    }
}

/// <summary>
/// Hop hoi thoai phong cach Tet: bang son mai do vien vang o duoi man hinh, bang ten NPC,
/// chu hien dan tung ky tu, lua chon hoi thoai va Dialogue Event.
/// Tu tao khi chay (khong can prefab). Goi DialogueUI.Play(lines, choices, onFinished).
/// Dieu khien: [E] / Space / Enter / click = hien het cau hoac sang cau tiep,
/// [1]-[5] hoac chuot = chon, [Esc] = bo qua toi phan lua chon (hoac ket thuc).
/// Viet {ten} trong cau thoai / lua chon de chen ten nguoi choi.
/// Trong luc hoi thoai game tam dung (giong tui do).
/// </summary>
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    public static bool IsOpen => Instance != null && Instance.open;

    /// <summary>Phat ra khi nguoi choi chon mot lua chon co eventId.</summary>
    public static event Action<string> DialogueEvent;

    // ------------------------------------------------------------------ mau / kich thuoc

    private static readonly Color Gold = new Color(1f, 0.84f, 0.42f, 1f);
    private static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    private static readonly Color ThoughtColor = new Color(1f, 0.95f, 0.84f, 0.8f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.35f);

    private const float PanelWidth = 1360f;
    private const float PanelHeight = 260f;
    private const float PanelBottom = 48f;
    private const int MaxChoices = 6;

    [SerializeField] private Font font;
    [Tooltip("So ky tu hien moi giay (0 = hien ca cau ngay)")]
    [SerializeField, Min(0f)] private float charactersPerSecond = 45f;
    [SerializeField] private float fadeSeconds = 0.18f;

    // ------------------------------------------------------------------ trang thai

    private bool open;
    private int openedFrame = -1;
    private float previousTimeScale = 1f;
    private bool releasePending;
    private int releaseFrame = -1;

    private readonly Queue<GuideLine> queue = new Queue<GuideLine>();
    private List<DialogueChoice> pendingChoices;
    private Action<int> onFinished;
    private int chosenIndex = -1;
    private int choiceFrame = -1;
    private bool choicesShown;

    private string fullText = "";
    private float visibleChars;
    private bool typing;

    // ------------------------------------------------------------------ UI

    private CanvasGroup rootGroup;
    private RectTransform nameplate;
    private Text speakerText;
    private Text bodyText;
    private CanvasGroup continueGroup;
    private RectTransform continueMai;
    private CanvasGroup choiceGroup;
    private RectTransform choiceColumn;
    private readonly List<TitleMenuButton> choiceButtons = new List<TitleMenuButton>();
    private readonly List<Text> choiceLabels = new List<Text>();
    private float targetAlpha;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindFirstObjectByType<DialogueUI>() != null)
            return;

        new GameObject("DialogueUI").AddComponent<DialogueUI>();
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
            Finish(false);
        else
            ReleaseGameplay();

        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (open)
            Finish(false);
        else
            ReleaseGameplay();
    }

    // ------------------------------------------------------------------ API

    /// <summary>
    /// Mo hoi thoai. choices (khong bat buoc) hien sau cau cuoi.
    /// onFinished nhan chi so lua chon da chon (-1 neu khong co lua chon / bi ngat).
    /// Tra ve false neu dang co menu khac mo hoac khong co cau nao.
    /// </summary>
    public static bool Play(IEnumerable<GuideLine> lines, IList<DialogueChoice> choices = null,
        Action<int> onFinished = null)
    {
        if (Instance == null)
            new GameObject("DialogueUI").AddComponent<DialogueUI>();

        return Instance.Begin(lines, choices, onFinished);
    }

    /// <summary>Ngat hoi thoai dang mo (khong chon gi).</summary>
    public static void Stop()
    {
        if (IsOpen)
            Instance.Finish(false);
    }

    private bool Begin(IEnumerable<GuideLine> lines, IList<DialogueChoice> choices, Action<int> finished)
    {
        // Hoi thoai vua dong (chua tra quyen dieu khien) van cho mo tiep hoi thoai moi, vd tu onFinished
        if (open || (UIState.IsMenuOpen && !releasePending))
            return false;

        queue.Clear();
        if (lines != null)
        {
            foreach (var line in lines)
            {
                if (line != null && !string.IsNullOrEmpty(line.text))
                    queue.Enqueue(line);
            }
        }

        pendingChoices = null;
        if (choices != null)
        {
            foreach (var choice in choices)
            {
                if (choice == null || string.IsNullOrEmpty(choice.text))
                    continue;

                pendingChoices ??= new List<DialogueChoice>();
                if (pendingChoices.Count < MaxChoices)
                    pendingChoices.Add(choice);
            }
        }

        if (queue.Count == 0 && pendingChoices == null)
            return false;

        open = true;
        openedFrame = Time.frameCount;
        onFinished = finished;
        chosenIndex = -1;
        choicesShown = false;

        if (releasePending)
        {
            // Giu nguyen trang thai tam dung cua hoi thoai truoc
            releasePending = false;
        }
        else
        {
            UIState.OpenMenu();
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            ActionSfx.Play(ActionSound.DialogueOpen);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();

        // Phu de cu cua GuideHUD se de len hop thoai, tat di
        var hud = FindFirstObjectByType<GuideHUD>();
        if (hud != null)
            hud.ClearSubtitles();

        SetChoicesVisible(false);
        rootGroup.blocksRaycasts = true;
        targetAlpha = 1f;

        if (queue.Count > 0)
            ShowNextLine();
        else
            ShowChoices();

        return true;
    }

    // ------------------------------------------------------------------ cap nhat

    private void Update()
    {
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, targetAlpha, step);

        if (releasePending && Time.frameCount > releaseFrame)
            ReleaseGameplay();

        if (!open)
            return;

        if (typing)
        {
            visibleChars += charactersPerSecond * Time.unscaledDeltaTime;
            if (charactersPerSecond <= 0f || visibleChars >= fullText.Length)
                CompleteLine();
            else
                bodyText.text = fullText.Substring(0, Mathf.FloorToInt(visibleChars));
        }

        AnimateContinue();

        // Frame vua mo / vua chon: phim dung de mo hoac chon khong duoc tinh la "sang cau tiep"
        if (Time.frameCount == openedFrame || Time.frameCount == choiceFrame)
            return;

        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;

        if (choicesShown)
        {
            HandleChoiceKeys(keyboard);
            return;
        }

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            SkipAll();
            return;
        }

        bool advance =
            (keyboard != null && (keyboard.eKey.wasPressedThisFrame ||
                                  keyboard.spaceKey.wasPressedThisFrame ||
                                  keyboard.enterKey.wasPressedThisFrame ||
                                  keyboard.numpadEnterKey.wasPressedThisFrame)) ||
            (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame ||
                                 gamepad.buttonWest.wasPressedThisFrame)) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        if (advance)
            Advance();
    }

    private void Advance()
    {
        if (typing)
        {
            CompleteLine();
            return;
        }

        if (queue.Count > 0)
        {
            ActionSfx.Play(ActionSound.DialogueNext);
            ShowNextLine();
        }
        else if (pendingChoices != null && chosenIndex < 0)
            ShowChoices();
        else
            Finish(true);
    }

    /// <summary>Esc: bo qua cac cau con lai, toi thang phan lua chon (neu co) hoac ket thuc.</summary>
    private void SkipAll()
    {
        queue.Clear();
        typing = false;

        if (pendingChoices != null && chosenIndex < 0)
            ShowChoices();
        else
            Finish(true);
    }

    private void ShowNextLine()
    {
        var line = queue.Dequeue();
        bool isThought = string.IsNullOrEmpty(line.speaker);

        nameplate.gameObject.SetActive(!isThought);
        speakerText.text = isThought ? "" : PlayerProfile.Format(line.speaker);
        bodyText.fontStyle = isThought ? FontStyle.Italic : FontStyle.Normal;
        bodyText.color = isThought ? ThoughtColor : Cream;

        // {ten} trong cau thoai = ten nguoi choi
        fullText = PlayerProfile.Format(line.text ?? "");
        visibleChars = 0f;
        typing = true;
        bodyText.text = "";
        continueGroup.alpha = 0f;
    }

    private void CompleteLine()
    {
        typing = false;
        bodyText.text = fullText;
    }

    private void AnimateContinue()
    {
        float target = !typing && !choicesShown ? 1f : 0f;
        continueGroup.alpha = Mathf.MoveTowards(continueGroup.alpha, target, Time.unscaledDeltaTime * 6f);

        float bob = Mathf.Sin(Time.unscaledTime * 4f) * 5f;
        continueMai.anchoredPosition = new Vector2(0f, bob);
        continueMai.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 40f);
    }

    // ------------------------------------------------------------------ lua chon

    private void ShowChoices()
    {
        typing = false;
        choicesShown = true;

        for (int i = 0; i < choiceButtons.Count; i++)
        {
            bool used = i < pendingChoices.Count;
            var button = choiceButtons[i];
            button.gameObject.SetActive(used);
            button.ResetEntrance();

            if (used)
            {
                choiceLabels[i].text = (i + 1) + ".  " + PlayerProfile.Format(pendingChoices[i].text);
                button.PlayEntrance(i * 0.08f);
            }
        }

        // Dieu huong len/xuong vong tron giua cac lua chon dang hien
        int n = pendingChoices.Count;
        for (int i = 0; i < n; i++)
        {
            choiceButtons[i].Button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = choiceButtons[(i - 1 + n) % n].Button,
                selectOnDown = choiceButtons[(i + 1) % n].Button
            };
        }

        float height = n * 72f + (n - 1) * 14f;
        choiceColumn.sizeDelta = new Vector2(choiceColumn.sizeDelta.x, height);

        SetChoicesVisible(true);
        EventSystem.current?.SetSelectedGameObject(choiceButtons[0].gameObject);
    }

    private void HandleChoiceKeys(Keyboard keyboard)
    {
        if (keyboard == null)
            return;

        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
        Key[] numpad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6 };

        for (int i = 0; i < pendingChoices.Count; i++)
        {
            if (keyboard[keys[i]].wasPressedThisFrame || keyboard[numpad[i]].wasPressedThisFrame)
            {
                Choose(i);
                return;
            }
        }

        // Giu mot lua chon luon duoc chon de dung mui ten / tay cam
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null &&
            (keyboard.upArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame))
        {
            EventSystem.current.SetSelectedGameObject(choiceButtons[0].gameObject);
        }
    }

    private void Choose(int index)
    {
        if (!choicesShown || pendingChoices == null || index < 0 || index >= pendingChoices.Count)
            return;

        var choice = pendingChoices[index];
        chosenIndex = index;
        ActionSfx.Play(ActionSound.DialogueChoice);
        choiceFrame = Time.frameCount;
        choicesShown = false;
        SetChoicesVisible(false);
        EventSystem.current?.SetSelectedGameObject(null);

        ApplyChoice(choice);

        foreach (var line in choice.reply)
        {
            if (line != null && !string.IsNullOrEmpty(line.text))
                queue.Enqueue(line);
        }

        if (queue.Count > 0)
            ShowNextLine();
        else
            Finish(true);
    }

    /// <summary>Ap dung ket qua lua chon: Niem Tin, Quest (Custom) va su kien hoi thoai.</summary>
    public static void ApplyChoice(DialogueChoice choice)
    {
        if (choice == null)
            return;

        choice.onSelected?.Invoke();

        // Moi lua chon chi tinh Niem Tin 1 lan (noi lai / chon lai khong cong them)
        if (choice.trustDelta != 0)
        {
            string key = string.IsNullOrEmpty(choice.trustKey) ? "dialogue:" + choice.text : choice.trustKey;
            string reason = string.IsNullOrEmpty(choice.trustReason) ? "Hội thoại: " + choice.text : choice.trustReason;
            VillageTrustManager.Instance.AddOnce(key, choice.trustDelta, reason);
        }

        // Trao vat pham truoc khi bao quest, de lan luu khi quest hoan thanh da co mon do nay
        if (!string.IsNullOrEmpty(choice.itemId))
        {
            // Ong do viet chu: tieng but long truoc tieng nhan do
            if (choice.itemId.StartsWith("chu_"))
                ActionSfx.Play(ActionSound.CalligraphyBrush);
            InventoryManager.Instance.Add(choice.itemId, 1);
        }

        if (!string.IsNullOrEmpty(choice.eventId))
        {
            QuestManager.Instance.Report(ObjectiveType.Custom, choice.eventId);
            DialogueEvent?.Invoke(choice.eventId);
        }
    }

    private void SetChoicesVisible(bool visible)
    {
        choiceGroup.alpha = visible ? 1f : 0f;
        choiceGroup.interactable = visible;
        choiceGroup.blocksRaycasts = visible;
    }

    // ------------------------------------------------------------------ ket thuc

    private void Finish(bool invokeCallback)
    {
        if (!open)
            return;

        open = false;
        typing = false;
        choicesShown = false;
        queue.Clear();
        SetChoicesVisible(false);
        rootGroup.blocksRaycasts = false;
        targetAlpha = 0f;
        EventSystem.current?.SetSelectedGameObject(null);

        // Tra quyen dieu khien o frame sau: phim Space / E / click dung de dong hoi thoai
        // khong duoc tinh them la nhay / tuong tac / danh trong cung frame
        releasePending = true;
        releaseFrame = Time.frameCount;
        if (!invokeCallback)
            ReleaseGameplay();

        var callback = onFinished;
        onFinished = null;
        pendingChoices = null;
        if (invokeCallback)
            callback?.Invoke(chosenIndex);
    }

    /// <summary>Bo tam dung, khoa chuot lai (neu dang o map choi) va dong trang thai menu.</summary>
    private void ReleaseGameplay()
    {
        if (!releasePending)
            return;

        releasePending = false;
        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;

        // Chi khoa chuot lai khi dang o map choi (co Player)
        if (GameProgress.SceneHasPlayer(SceneManager.GetActiveScene()))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        UIState.CloseMenu();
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
        var canvasGO = new GameObject("DialogueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 55; // tren GuideHUD (50) / icon nhiem vu (52), duoi tui do (60)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = NewRect("Root", canvasGO.transform);
        Stretch(root);
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();
        rootGroup.alpha = 0f;
        rootGroup.blocksRaycasts = false;

        // Lam toi nhe phia duoi man hinh cho de doc chu
        var dim = NewImage("Dim", root, null, DimColor);
        dim.rectTransform.anchorMin = Vector2.zero;
        dim.rectTransform.anchorMax = new Vector2(1f, 0.42f);
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
        dim.raycastTarget = true; // chan click xuyen xuong game

        // Bang thoai chinh
        var panel = NewImage("Panel", root, TetUISprites.Plaque, Color.white);
        panel.type = Image.Type.Sliced;
        var panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, PanelBottom);
        panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);

        bodyText = NewText("Body", panelRect, 34, Cream, TextAnchor.UpperLeft);
        bodyText.lineSpacing = 1.12f;
        var bodyRect = bodyText.rectTransform;
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(70f, 56f);
        bodyRect.offsetMax = new Vector2(-70f, -54f);

        // Bang ten NPC, de len mep tren ben trai cua bang thoai
        var plate = NewImage("Nameplate", panelRect, TetUISprites.Plaque, Color.white);
        plate.type = Image.Type.Sliced;
        nameplate = plate.rectTransform;
        nameplate.anchorMin = nameplate.anchorMax = new Vector2(0f, 1f);
        nameplate.pivot = new Vector2(0f, 0.5f);
        nameplate.anchoredPosition = new Vector2(56f, 4f);
        nameplate.sizeDelta = new Vector2(330f, 72f);

        var mai = NewImage("Mai", nameplate, TetUISprites.MaiFlower, Color.white);
        mai.rectTransform.anchorMin = mai.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        mai.rectTransform.anchoredPosition = new Vector2(40f, 0f);
        mai.rectTransform.sizeDelta = new Vector2(34f, 34f);

        speakerText = NewText("Speaker", nameplate, 30, Gold, TextAnchor.MiddleLeft);
        speakerText.fontStyle = FontStyle.Bold;
        speakerText.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(speakerText.rectTransform);
        speakerText.rectTransform.offsetMin = new Vector2(68f, 0f);
        speakerText.rectTransform.offsetMax = new Vector2(-20f, 0f);

        // Goi y "tiep" o goc duoi phai
        var cont = NewRect("Continue", panelRect);
        cont.anchorMin = cont.anchorMax = new Vector2(1f, 0f);
        cont.pivot = new Vector2(1f, 0f);
        cont.anchoredPosition = new Vector2(-56f, 30f);
        cont.sizeDelta = new Vector2(240f, 40f);
        continueGroup = cont.gameObject.AddComponent<CanvasGroup>();
        continueGroup.alpha = 0f;
        continueGroup.blocksRaycasts = false;

        var contText = NewText("Text", cont, 24, new Color(1f, 0.9f, 0.7f, 0.85f), TextAnchor.MiddleRight);
        contText.text = "<color=#FFD86B>[E]</color> Tiếp";
        Stretch(contText.rectTransform);
        contText.rectTransform.offsetMax = new Vector2(-42f, 0f);

        var contMaiHolder = NewRect("MaiHolder", cont);
        contMaiHolder.anchorMin = contMaiHolder.anchorMax = new Vector2(1f, 0.5f);
        contMaiHolder.pivot = new Vector2(1f, 0.5f);
        contMaiHolder.sizeDelta = new Vector2(30f, 30f);
        var contMai = NewImage("Mai", contMaiHolder, TetUISprites.MaiFlower, Color.white);
        continueMai = contMai.rectTransform;
        continueMai.sizeDelta = new Vector2(30f, 30f);

        // Cot lua chon, nam tren bang thoai ben phai
        var choicesRoot = NewRect("Choices", root);
        Stretch(choicesRoot);
        choiceGroup = choicesRoot.gameObject.AddComponent<CanvasGroup>();

        choiceColumn = NewRect("Column", choicesRoot);
        choiceColumn.anchorMin = choiceColumn.anchorMax = new Vector2(0.5f, 0f);
        choiceColumn.pivot = new Vector2(1f, 0f);
        choiceColumn.anchoredPosition = new Vector2(PanelWidth * 0.5f - 20f, PanelBottom + PanelHeight + 26f);
        choiceColumn.sizeDelta = new Vector2(640f, 72f);

        var layout = choiceColumn.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        for (int i = 0; i < MaxChoices; i++)
        {
            int index = i;
            var button = TitleMenuButton.Create(choiceColumn, "", font, 28, 72f, () => Choose(index));
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.alignment = TextAnchor.MiddleCenter;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            choiceButtons.Add(button);
            choiceLabels.Add(label);
            button.gameObject.SetActive(false);
        }

        SetChoicesVisible(false);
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
