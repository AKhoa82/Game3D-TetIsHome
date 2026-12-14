using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Icon bao li xi do goc tren phai man hinh choi (kem so viec con lai).
/// Bam vao icon hoac nhan [M] de tha xuong danh sach nhiem vu ngay duoi icon (khong dung game).
/// Kem bang thong bao giua man hinh: "Nhiem vu moi" / "Hoan thanh" / "That bai"
/// (nhan nhieu nhiem vu mot luc thi gop lai mot bang).
/// Tu tao khi game chay, khong can dat vao Scene.
/// </summary>
public class QuestTrackerUI : MonoBehaviour
{
    public static QuestTrackerUI Instance { get; private set; }

    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [Header("Thoi gian")]
    [SerializeField] private float fadeSeconds = 0.25f;
    [SerializeField] private float bannerSeconds = 2.8f;
    [SerializeField] private float dropdownSeconds = 0.15f;

    [Header("Danh sach nhiem vu")]
    [Tooltip("Chieu cao toi da cua phan danh sach (don vi canvas 1920x1080). Dai hon thi cuon chuot de xem.")]
    [SerializeField] private float maxListHeight = 460f;
    [Tooltip("So pixel cuon moi nac lan chuot")]
    [SerializeField] private float wheelStep = 70f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    private static readonly Color LiXiRed = new Color(0.86f, 0.12f, 0.08f, 1f);
    private static readonly Color SealFlowerColor = new Color(0.85f, 0.25f, 0.1f, 1f);
    private static readonly Color DropdownBack = new Color(0.10f, 0.03f, 0.02f, 0.93f);
    private static readonly Color BadgeColor = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color BadgeText = new Color(0.55f, 0.05f, 0.03f, 1f);
    private static readonly Color MutedText = new Color(1f, 1f, 1f, 0.7f);
    private static readonly Color BannerBack = new Color(0.05f, 0.03f, 0.02f, 0.5f);
    private static readonly Color BannerOutline = new Color(1f, 0.85f, 0.42f, 0.35f);
    private const string DoneColor = "#9FF28C";
    private const string FailColor = "#FF8C73";

    private const float IconSize = 84f;
    private const float ScreenMargin = 36f;
    private const float DropdownWidth = 500f;
    private const int DropdownPadX = 26;
    private const float ScrollbarWidth = 6f;
    private const float ScrollbarGap = 16f;
    // Phan chiem cho phia tren danh sach (icon + tieu de) va chua lai phia duoi man hinh
    private const float ReservedTop = 250f;
    private const float ReservedBottom = 200f;

    // Icon
    private CanvasGroup iconGroup;
    private RectTransform iconRect;
    private GameObject badge;
    private Text badgeText;
    private bool iconHovered;
    private float iconPulse;

    // Danh sach tha xuong
    private CanvasGroup dropdownGroup;
    private RectTransform dropdownRect;
    private Text dropdownHeader;
    private Text dropdownBody;
    private ScrollRect dropdownScroll;
    private LayoutElement scrollLayout;
    private RectTransform canvasRect;
    private float bodyHeight;
    private float viewportHeight;
    private float activeQuestOffset = -1f;
    private bool dropdownOpen;
    // Khung mo thi tha con tro de camera dung yen; dong thi khoa lai (chi khi chinh khung da tha)
    private bool releasedCursor;
    private bool cursorWasVisible;
    private float dropdownProgress;

    // Bang thong bao
    private CanvasGroup bannerGroup;
    private Text bannerHeader;
    private Text bannerTitle;
    private Text bannerDetail;
    private readonly Queue<(string header, string title, string detail)> bannerQueue =
        new Queue<(string, string, string)>();
    private Coroutine bannerRoutine;
    private readonly List<QuestProgress> startedThisFrame = new List<QuestProgress>();

    private bool inGameplayScene;
    private QuestManager quests;

    public bool IsDropdownOpen => dropdownOpen;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindFirstObjectByType<QuestTrackerUI>() != null)
            return;

        new GameObject("QuestTrackerUI").AddComponent<QuestTrackerUI>();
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
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void Start()
    {
        quests = QuestManager.Instance;
        quests.OnChanged += Refresh;
        quests.OnQuestStarted += HandleStarted;
        quests.OnQuestUpdated += HandleUpdated;
        quests.OnQuestCompleted += HandleCompleted;
        quests.OnQuestFailed += HandleFailed;
        Refresh();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (quests != null)
        {
            quests.OnChanged -= Refresh;
            quests.OnQuestStarted -= HandleStarted;
            quests.OnQuestUpdated -= HandleUpdated;
            quests.OnQuestCompleted -= HandleCompleted;
            quests.OnQuestFailed -= HandleFailed;
        }

        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        // Chi hien icon o map choi (co Player), an o man hinh tieu de / intro
        inGameplayScene = GameProgress.SceneHasPlayer(scene);
        releasedCursor = false; // scene moi tu quan ly con tro (man hinh tieu de can chuot tu do)
        SetDropdown(false, true);

        if (inGameplayScene)
            EnsureEventSystem();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        esGO.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ------------------------------------------------------------------ cap nhat moi frame

    private void Update()
    {
        // An icon khi dang mo tui do / cai dat
        bool visible = inGameplayScene && !UIState.IsMenuOpen;
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        iconGroup.alpha = Mathf.MoveTowards(iconGroup.alpha, visible ? 1f : 0f, step);
        iconGroup.blocksRaycasts = visible;
        iconGroup.interactable = visible;

        if (!visible && dropdownOpen)
            SetDropdown(false);

        // Bam chuot ra ngoai khung -> camera khoa chuot lai -> dong khung luon
        if (dropdownOpen && releasedCursor && Cursor.lockState == CursorLockMode.Locked)
        {
            releasedCursor = false;
            SetDropdown(false);
        }

        Keyboard keyboard = Keyboard.current;
        if (visible && keyboard != null)
        {
            if (keyboard.mKey.wasPressedThisFrame)
                SetDropdown(!dropdownOpen);
            else if (dropdownOpen && keyboard.escapeKey.wasPressedThisFrame)
                SetDropdown(false);
        }

        if (dropdownOpen)
            HandleWheel();

        AnimateIcon();
        AnimateDropdown();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // F10 (chi khi test): xong ngay muc tieu dang lam cua nhiem vu dang theo doi
        if (keyboard != null && keyboard.f10Key.wasPressedThisFrame && quests != null && quests.Tracked != null)
            quests.ForceCompleteCurrentObjective(quests.Tracked.Quest.id);
#endif
    }

    /// <summary>Nhan "Phu" sau ten nhiem vu phu (khong lam cung khong bi phat).</summary>
    private static string OptionalTag(QuestData quest) =>
        quest != null && quest.optional ? "  <size=16><color=#9FD7FF>[Phụ]</color></size>" : "";

    private void LateUpdate()
    {
        // Gop cac nhiem vu nhan cung luc thanh mot bang thong bao
        if (startedThisFrame.Count == 0)
            return;

        if (startedThisFrame.Count == 1)
        {
            var quest = startedThisFrame[0].Quest;
            ShowBanner("NHIỆM VỤ MỚI", quest.Title, quest.description);
        }
        else
        {
            ShowBanner("NHIỆM VỤ MỚI", startedThisFrame.Count + " việc cần làm mới",
                "Bấm vào biểu tượng nhiệm vụ hoặc nhấn <color=" + GuideHUD.KeyColor + ">[M]</color> để xem");
        }

        startedThisFrame.Clear();
    }

    private void AnimateIcon()
    {
        iconPulse = Mathf.Max(0f, iconPulse - Time.unscaledDeltaTime * 2.2f);
        float pulse = Mathf.Sin(iconPulse * Mathf.PI) * 0.12f;
        float hover = iconHovered || dropdownOpen ? 0.06f : 0f;
        float scale = 1f + hover + pulse;
        iconRect.localScale = Vector3.Lerp(iconRect.localScale, new Vector3(scale, scale, 1f),
            1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
    }

    private void AnimateDropdown()
    {
        float target = dropdownOpen ? 1f : 0f;
        float step = dropdownSeconds <= 0f ? 1f : Time.unscaledDeltaTime / dropdownSeconds;
        dropdownProgress = Mathf.MoveTowards(dropdownProgress, target, step);

        float eased = Mathf.SmoothStep(0f, 1f, dropdownProgress);
        dropdownGroup.alpha = eased;
        dropdownRect.localScale = new Vector3(1f, Mathf.Lerp(0.85f, 1f, eased), 1f);
        dropdownGroup.blocksRaycasts = dropdownOpen;
    }

    // ------------------------------------------------------------------ mo / dong danh sach

    public void ToggleDropdown()
    {
        SetDropdown(!dropdownOpen);
    }

    private void SetDropdown(bool open, bool instant = false)
    {
        bool opening = open && inGameplayScene && !dropdownOpen;
        bool closing = dropdownOpen && !(open && inGameplayScene);
        dropdownOpen = open && inGameplayScene;

        if (opening)
        {
            ReleaseCursor();
            if (!instant)
                GameSfx.Play(GameSfx.Sound.QuestOpen);
        }
        else if (closing)
            RestoreCursor();

        if (dropdownOpen)
            Refresh();

        // Moi mo: cuon toi nhiem vu dang lam (neu danh sach dai)
        if (opening)
            ScrollTo(activeQuestOffset >= 0f ? activeQuestOffset - 8f : 0f);

        if (instant)
        {
            dropdownProgress = dropdownOpen ? 1f : 0f;
            if (dropdownGroup != null)
                AnimateDropdown();
        }
    }

    private void ReleaseCursor()
    {
        // Con tro dang khoa = camera dang xoay theo chuot -> tha ra de lan/keo danh sach
        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        cursorWasVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        releasedCursor = true;
    }

    private void RestoreCursor()
    {
        if (!releasedCursor)
            return;

        releasedCursor = false;

        // Dong vi mo tui do / tam dung thi de menu do tu quan ly con tro
        if (UIState.IsMenuOpen || Cursor.lockState == CursorLockMode.Locked)
            return;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = cursorWasVisible;
    }

    // ------------------------------------------------------------------ noi dung

    private void Refresh()
    {
        var active = quests != null ? quests.GetQuests(QuestState.Active) : new List<QuestProgress>();
        badge.SetActive(active.Count > 0);
        badgeText.text = active.Count > 9 ? "9+" : active.Count.ToString();

        // Danh sach theo thu tu choi (QuestData.order): viec da xong, dang lam va chua toi luot.
        // Nhiem vu khong tu nhan va chua nhan (vd cho map Cho Tet) thi khong hien.
        var entries = new List<QuestData>();
        foreach (var quest in QuestDatabase.AllInOrder())
        {
            var state = quests != null ? quests.GetState(quest.id) : QuestState.NotStarted;
            if (state != QuestState.NotStarted || quest.autoStart)
                entries.Add(quest);
        }

        int done = 0;
        foreach (var quest in entries)
        {
            if (quests != null && quests.IsCompleted(quest.id))
                done++;
        }

        dropdownHeader.text = "VIỆC CẦN LÀM  <color=#FFFFFFAA>(" + done + "/" + entries.Count + ")</color>";

        var lines = new List<string>();
        int activeLine = -1;
        if (entries.Count == 0)
            lines.Add("<color=#FFFFFFAA>Chưa có việc nào cần làm.</color>");

        for (int n = 0; n < entries.Count; n++)
        {
            var quest = entries[n];
            var p = quests != null ? quests.Get(quest.id) : null;
            string number = (n + 1) + ".  ";

            if (n > 0)
                lines.Add("<size=8> </size>");

            if (p == null)
            {
                // Chua toi luot: chu mo
                // Viec cua ngay sau: noi ro ngay nao mo
                string locked = quest.availableFromDay > DayNightManager.Instance.Day
                    ? "(từ " + DayNightManager.DayLabel(quest.availableFromDay) + ")"
                    : "(chưa mở)";
                lines.Add("<color=#FFFFFF66>" + number + quest.Title + OptionalTag(quest) +
                          "  <size=18>" + locked + "</size></color>");
                continue;
            }

            if (p.State == QuestState.Completed)
            {
                lines.Add("<color=" + DoneColor + ">" + number + quest.Title + "  <size=18>(xong)</size></color>");
                continue;
            }

            if (p.State == QuestState.Failed)
            {
                lines.Add("<color=" + FailColor + ">" + number + quest.Title + "  <size=18>(thất bại)</size></color>");
                continue;
            }

            // Dang lam: ten vang + tung muc tieu
            bool tracked = quests != null && quests.Tracked == p;
            if (activeLine < 0 || tracked)
                activeLine = lines.Count;

            string progressLabel = "";
            if (quest.id == QuestManager.LuckyMoneyQuestId)
            {
                int received = 0;
                for (int i = 0; i < p.ObjectiveCount; i++)
                    if (p.IsObjectiveDone(i)) received++;
                progressLabel = " (" + received + "/" + p.ObjectiveCount + ")";
            }
            lines.Add("<color=" + GuideHUD.KeyColor + "><b>" + number + quest.Title + progressLabel + "</b></color>" +
                      OptionalTag(quest) +
                      (string.IsNullOrEmpty(quest.giverName)
                          ? ""
                          : "  <size=18><color=#FFFFFF99>· " + quest.giverName + "</color></size>"));

            for (int i = 0; i < p.ObjectiveCount; i++)
            {
                if (p.IsObjectiveVisible(i))
                    lines.Add(FormatObjective(p, i));
            }
        }

        dropdownBody.text = string.Join("\n", lines);
        LayoutBody(lines, activeLine);
    }

    /// <summary>
    /// Khung danh sach cao vua noi dung, toi da maxListHeight; dai hon thi hien thanh cuon.
    /// </summary>
    private void LayoutBody(List<string> lines, int activeLine)
    {
        float fullWidth = DropdownWidth - DropdownPadX * 2;
        float maxHeight = MaxListHeight();

        float height = MeasureText(dropdownBody.text, fullWidth);
        bool scrolls = height > maxHeight + 0.5f;
        float width = scrolls ? fullWidth - ScrollbarGap : fullWidth;
        if (scrolls)
            height = MeasureText(dropdownBody.text, width);

        bodyHeight = height;
        viewportHeight = Mathf.Min(height, maxHeight);
        activeQuestOffset = activeLine > 0
            ? MeasureText(string.Join("\n", lines.GetRange(0, activeLine)), width)
            : activeLine == 0 ? 0f : -1f;

        var content = dropdownBody.rectTransform;
        content.sizeDelta = new Vector2(scrolls ? -ScrollbarGap : 0f, height);
        scrollLayout.preferredHeight = viewportHeight;
        dropdownScroll.verticalScrollbar.gameObject.SetActive(scrolls);

        LayoutRebuilder.ForceRebuildLayoutImmediate(dropdownRect);
        ScrollTo(content.anchoredPosition.y); // giu vi tri cuon, kep lai neu noi dung ngan di
    }

    private float MaxListHeight()
    {
        // Man hinh thap (vd 16:10, cua so nho) thi khung ngan lai cho vua
        float canvasHeight = canvasRect != null && canvasRect.rect.height > 0f ? canvasRect.rect.height : 1080f;
        return Mathf.Clamp(canvasHeight - ReservedTop - ReservedBottom, 160f, maxListHeight);
    }

    private float MeasureText(string text, float width)
    {
        var settings = dropdownBody.GetGenerationSettings(new Vector2(width, 0f));
        float height = dropdownBody.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) /
                       dropdownBody.pixelsPerUnit;
        return Mathf.Ceil(height) + 4f; // chua cho dau tieng Viet / net duoi
    }

    private void ScrollTo(float y)
    {
        if (dropdownScroll == null)
            return;

        float maxScroll = Mathf.Max(0f, bodyHeight - viewportHeight);
        dropdownScroll.StopMovement();
        dropdownBody.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, maxScroll));
    }

    private void HandleWheel()
    {
        // Doc truc tiep tu chuot: con tro thuong bi khoa giua man hinh nen ScrollRect khong nhan duoc lan chuot
        Mouse mouse = Mouse.current;
        if (mouse == null || bodyHeight <= viewportHeight)
            return;

        float y = mouse.scroll.ReadValue().y;
        if (Mathf.Approximately(y, 0f))
            return;

        // Tuy cau hinh Input System: 1 nac = 1 hoac 120
        float notches = Mathf.Abs(y) >= 20f ? y / 120f : y;
        ScrollTo(dropdownBody.rectTransform.anchoredPosition.y - notches * wheelStep);
    }

    private static string FormatObjective(QuestProgress p, int index)
    {
        var objective = p.Quest.objectives[index];
        string text = string.IsNullOrEmpty(objective.description) ? objective.targetId : objective.description;

        if (objective.amount > 1)
            text += "  " + p.GetProgress(index) + "/" + objective.amount;

        return p.IsObjectiveDone(index)
            ? "<color=" + DoneColor + ">   •  " + text + "</color>"
            : "   <color=" + GuideHUD.KeyColor + ">•</color>  " + text;
    }

    // ------------------------------------------------------------------ su kien quest

    private void HandleStarted(QuestProgress p)
    {
        startedThisFrame.Add(p);
        iconPulse = 1f;
    }

    private void HandleUpdated(QuestProgress p)
    {
        iconPulse = 1f;
    }

    private void HandleCompleted(QuestProgress p)
    {
        iconPulse = 1f;
        ShowBanner("<color=" + DoneColor + ">HOÀN THÀNH</color>", p.Quest.Title, RewardText(p.Quest));
    }

    private void HandleFailed(QuestProgress p)
    {
        string detail = p.Quest.trustPenalty > 0 ? "Niềm tin của làng -" + p.Quest.trustPenalty : "";
        ShowBanner("<color=" + FailColor + ">THẤT BẠI</color>", p.Quest.Title, detail);
    }

    private static string RewardText(QuestData quest)
    {
        var parts = new List<string>();

        if (quest.coinReward > 0)
            parts.Add("+" + quest.coinReward + " xu");

        foreach (var reward in quest.itemRewards)
        {
            var item = ItemDatabase.Get(reward.itemId);
            parts.Add((item != null ? item.DisplayName : reward.itemId) + (reward.amount > 1 ? " x" + reward.amount : ""));
        }

        if (quest.trustReward != 0)
            parts.Add("Niềm tin " + (quest.trustReward > 0 ? "+" : "") + quest.trustReward);

        return parts.Count > 0 ? "Phần thưởng:  " + string.Join("   ·   ", parts) : "";
    }

    // ------------------------------------------------------------------ bang thong bao

    public void ShowBanner(string header, string title, string detail)
    {
        bannerQueue.Enqueue((header, title, detail ?? ""));

        if (bannerRoutine == null && isActiveAndEnabled)
            bannerRoutine = StartCoroutine(PlayBanners());
    }

    private IEnumerator PlayBanners()
    {
        while (bannerQueue.Count > 0)
        {
            var (header, title, detail) = bannerQueue.Dequeue();
            bannerHeader.text = header;
            bannerTitle.text = title;
            bannerDetail.text = detail;

            yield return Fade(bannerGroup, 1f);
            yield return new WaitForSecondsRealtime(bannerSeconds);
            yield return Fade(bannerGroup, 0f);
        }

        bannerRoutine = null;
    }

    private IEnumerator Fade(CanvasGroup group, float target)
    {
        while (!Mathf.Approximately(group.alpha, target))
        {
            float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
            group.alpha = Mathf.MoveTowards(group.alpha, target, step);
            yield return null;
        }
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("QuestTrackerUI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 52; // tren GuideHUD (50), duoi tui do (60)
        canvasRect = (RectTransform)canvasGO.transform;

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildDropdown(canvasGO.transform);
        BuildIcon(canvasGO.transform);
        BuildBanner(canvasGO.transform);
    }

    private void BuildIcon(Transform root)
    {
        var holder = new GameObject("QuestIcon", typeof(RectTransform));
        holder.transform.SetParent(root, false);
        var holderRect = (RectTransform)holder.transform;
        Place(holderRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-ScreenMargin, -ScreenMargin),
            new Vector2(IconSize, IconSize + 26f));
        iconGroup = holder.AddComponent<CanvasGroup>();
        iconGroup.alpha = 0f;

        // Bao li xi do: than do, vien + nap gap + con dau vang, hoa mai o giua con dau
        var back = CreateImage("Button", holder.transform, TetUIIcons.LiXiBody, LiXiRed);
        back.raycastTarget = true;
        iconRect = back.rectTransform;
        Place(iconRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -IconSize * 0.5f),
            new Vector2(IconSize, IconSize));

        var trim = CreateImage("Trim", iconRect, TetUIIcons.LiXiTrim, Gold);
        Stretch(trim.rectTransform);

        var seal = CreateImage("SealFlower", iconRect, TetUISprites.MaiFlower, SealFlowerColor);
        Place(seal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            TetUIIcons.LiXiSealCenter * (IconSize * 0.5f), new Vector2(IconSize * 0.3f, IconSize * 0.3f));

        // So viec con lai (goc tren phai cua bao li xi)
        var badgeImage = CreateImage("Badge", iconRect, TetUIIcons.Dot, BadgeColor);
        Place(badgeImage.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-12f, -6f), new Vector2(32f, 32f));
        var badgeRing = CreateImage("Ring", badgeImage.rectTransform, TetUISprites.Ring, BadgeText);
        Stretch(badgeRing.rectTransform);
        badgeText = CreateText("Count", badgeImage.rectTransform, 19, BadgeText, TextAnchor.MiddleCenter);
        badgeText.fontStyle = FontStyle.Bold;
        Stretch(badgeText.rectTransform);
        badge = badgeImage.gameObject;

        // Goi y phim ben duoi icon
        var key = CreateText("KeyHint", holder.transform, 18, Gold, TextAnchor.MiddleCenter);
        key.fontStyle = FontStyle.Bold;
        key.text = "[M]";
        Place(key.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(IconSize, 24f));

        var button = back.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        var colors = button.colors;
        colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(ToggleDropdown);

        var hover = back.gameObject.AddComponent<HoverNotifier>();
        hover.Changed = over => iconHovered = over;
    }

    private void BuildDropdown(Transform root)
    {
        var back = CreateImage("QuestDropdown", root, TetUIIcons.RoundRect, DropdownBack);
        back.type = Image.Type.Sliced;
        back.raycastTarget = true;
        dropdownRect = back.rectTransform;
        dropdownRect.anchorMin = dropdownRect.anchorMax = new Vector2(1f, 1f);
        dropdownRect.pivot = new Vector2(1f, 1f);
        dropdownRect.anchoredPosition = new Vector2(-ScreenMargin + 6f, -ScreenMargin - IconSize - 40f);
        dropdownRect.sizeDelta = new Vector2(DropdownWidth, 0f);

        dropdownGroup = back.gameObject.AddComponent<CanvasGroup>();
        dropdownGroup.alpha = 0f;
        dropdownGroup.blocksRaycasts = false;

        var outline = CreateImage("Outline", dropdownRect, TetUIIcons.RoundRectOutline, Gold);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);
        outline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        // Mui nhon chi len icon
        var notch = CreateImage("Notch", dropdownRect, TetUIIcons.CaretDown, Gold);
        // Tam giac lat nguoc, nho len tren mep bang, thang hang voi tam icon
        Place(notch.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-IconSize * 0.5f - 6f, 8f), new Vector2(28f, 20f));
        notch.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
        notch.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        var layout = back.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(DropdownPadX, DropdownPadX, 18, 22);
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        back.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        dropdownHeader = CreateText("Header", dropdownRect, 24, Gold, TextAnchor.UpperLeft);
        dropdownHeader.fontStyle = FontStyle.Bold;

        var closeHint = CreateText("CloseHint", dropdownHeader.rectTransform, 18, MutedText, TextAnchor.MiddleRight);
        closeHint.text = "<color=" + GuideHUD.KeyColor + ">[M]</color> Đóng";
        Stretch(closeHint.rectTransform);

        var line = CreateImage("Separator", dropdownRect, null, new Color(Gold.r, Gold.g, Gold.b, 0.4f));
        line.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

        // Vung cuon: cao toi da MaxListHeight, cat phan thua (RectMask2D)
        var viewport = CreateImage("BodyScroll", dropdownRect, null, new Color(0f, 0f, 0f, 0f));
        viewport.raycastTarget = true; // de keo noi dung khi con tro dang tu do
        viewport.gameObject.AddComponent<RectMask2D>();
        scrollLayout = viewport.gameObject.AddComponent<LayoutElement>();
        scrollLayout.preferredHeight = 0f;

        dropdownBody = CreateText("Body", viewport.rectTransform, 23, Cream, TextAnchor.UpperLeft);
        dropdownBody.lineSpacing = 1.1f;
        var content = dropdownBody.rectTransform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;

        dropdownScroll = viewport.gameObject.AddComponent<ScrollRect>();
        dropdownScroll.viewport = viewport.rectTransform;
        dropdownScroll.content = content;
        dropdownScroll.horizontal = false;
        dropdownScroll.vertical = true;
        dropdownScroll.movementType = ScrollRect.MovementType.Clamped;
        dropdownScroll.scrollSensitivity = 0f; // lan chuot tu xu ly trong HandleWheel (tranh cuon 2 lan)
        dropdownScroll.verticalScrollbar = BuildScrollbar(viewport.rectTransform);
        dropdownScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

    private Scrollbar BuildScrollbar(RectTransform parent)
    {
        var track = CreateImage("Scrollbar", parent, null, new Color(Gold.r, Gold.g, Gold.b, 0.15f));
        track.raycastTarget = true;
        var rect = track.rectTransform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(ScrollbarWidth, 0f);

        var area = new GameObject("SlidingArea", typeof(RectTransform));
        area.transform.SetParent(rect, false);
        Stretch((RectTransform)area.transform);

        var handle = CreateImage("Handle", area.transform, null, new Color(Gold.r, Gold.g, Gold.b, 0.85f));
        handle.raycastTarget = true;
        Stretch(handle.rectTransform);

        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.handleRect = handle.rectTransform;
        bar.targetGraphic = handle;
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.gameObject.SetActive(false);
        return bar;
    }

    private void BuildBanner(Transform root)
    {
        // Nen toi trong suot nhe + vien vang mo (khong dung bang son mai do cho do noi)
        var plaque = CreateImage("QuestBanner", root, TetUIIcons.RoundRect, BannerBack);
        plaque.type = Image.Type.Sliced;
        var outline = CreateImage("Outline", plaque.transform, TetUIIcons.RoundRectOutline, BannerOutline);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);
        var rect = plaque.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 230f);
        rect.sizeDelta = new Vector2(860f, 150f);

        bannerGroup = plaque.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerGroup.interactable = false;

        bannerHeader = CreateText("Header", plaque.transform, 22, Gold, TextAnchor.MiddleCenter);
        bannerHeader.fontStyle = FontStyle.Bold;
        PlaceRow(bannerHeader.rectTransform, -18f, 30f);

        bannerTitle = CreateText("Title", plaque.transform, 38, Color.white, TextAnchor.MiddleCenter);
        bannerTitle.fontStyle = FontStyle.Bold;
        PlaceRow(bannerTitle.rectTransform, -48f, 48f);

        bannerDetail = CreateText("Detail", plaque.transform, 21, MutedText, TextAnchor.MiddleCenter);
        PlaceRow(bannerDetail.rectTransform, -98f, 32f);
    }

    // ------------------------------------------------------------------ helper

    private static void PlaceRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(48f, top - height);
        rect.offsetMax = new Vector2(-48f, top);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text CreateText(string name, Transform parent, int size, Color color, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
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
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }
}
