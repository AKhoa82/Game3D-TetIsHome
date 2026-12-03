using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Quest Tracker goc tren phai (quest dang theo doi + cac muc tieu, tien do 2/5)
/// va bang thong bao giua man hinh: "Nhiem vu moi" / "Hoan thanh" / "That bai".
/// Tu tao khi game chay, khong can dat vao Scene. Phong cach giong GuideHUD.
/// </summary>
public class QuestTrackerUI : MonoBehaviour
{
    public static QuestTrackerUI Instance { get; private set; }

    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [Header("Thoi gian")]
    [SerializeField] private float fadeSeconds = 0.25f;
    [SerializeField] private float bannerSeconds = 2.8f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelColor = new Color(0.05f, 0.03f, 0.02f, 0.55f);
    private static readonly Color MutedText = new Color(1f, 1f, 1f, 0.7f);
    private const string DoneColor = "#9FF28C";
    private const string FailColor = "#FF8C73";
    private const int MaxLines = 8;

    private CanvasGroup trackerGroup;
    private RectTransform trackerRect;
    private Text trackerHeader;
    private Text trackerTitle;
    private readonly List<Text> objectiveLines = new List<Text>();

    private CanvasGroup bannerGroup;
    private Text bannerHeader;
    private Text bannerTitle;
    private Text bannerDetail;
    private readonly Queue<(string header, string title, string detail)> bannerQueue =
        new Queue<(string, string, string)>();
    private Coroutine bannerRoutine;

    private float trackerAlphaTarget;
    private QuestManager quests;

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

    private void Update()
    {
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        trackerGroup.alpha = Mathf.MoveTowards(trackerGroup.alpha, trackerAlphaTarget, step);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // F10 (chi khi test): chua co quest thi nhan quest dau chuoi, co roi thi xong muc tieu hien tai
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.f10Key.wasPressedThisFrame)
            DebugAdvance();
#endif
    }

    // ------------------------------------------------------------------ quest tracker

    private void Refresh()
    {
        var p = quests != null ? quests.Tracked : null;
        trackerAlphaTarget = p != null ? 1f : 0f;

        if (p == null)
            return;

        var quest = p.Quest;
        trackerHeader.text = string.IsNullOrEmpty(quest.giverName)
            ? "NHIỆM VỤ"
            : "NHIỆM VỤ  ·  " + quest.giverName.ToUpper();
        trackerTitle.text = quest.Title;

        int line = 0;
        for (int i = 0; i < p.ObjectiveCount && line < MaxLines; i++)
        {
            if (!p.IsObjectiveVisible(i))
                continue;

            objectiveLines[line].text = FormatObjective(p, i);
            objectiveLines[line].gameObject.SetActive(true);
            line++;
        }

        for (; line < MaxLines; line++)
            objectiveLines[line].gameObject.SetActive(false);

        LayoutRebuilder.ForceRebuildLayoutImmediate(trackerRect);
    }

    private static string FormatObjective(QuestProgress p, int index)
    {
        var objective = p.Quest.objectives[index];
        string text = string.IsNullOrEmpty(objective.description) ? objective.targetId : objective.description;

        if (objective.amount > 1)
            text += "  " + p.GetProgress(index) + "/" + objective.amount;

        return p.IsObjectiveDone(index)
            ? "<color=" + DoneColor + ">•  " + text + "</color>"
            : "<color=" + GuideHUD.KeyColor + ">•</color>  " + text;
    }

    private IEnumerator Pulse()
    {
        float t = 0f;

        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.45f) * Mathf.PI) * 0.05f;
            trackerRect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        trackerRect.localScale = Vector3.one;
    }

    // ------------------------------------------------------------------ su kien quest

    private void HandleStarted(QuestProgress p)
    {
        ShowBanner("NHIỆM VỤ MỚI", p.Quest.Title, p.Quest.description);
    }

    private void HandleUpdated(QuestProgress p)
    {
        if (p == quests.Tracked && isActiveAndEnabled)
            StartCoroutine(Pulse());
    }

    private void HandleCompleted(QuestProgress p)
    {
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

    // ------------------------------------------------------------------ test

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void DebugAdvance()
    {
        var manager = QuestManager.Instance;

        if (manager.Tracked != null)
        {
            manager.ForceCompleteCurrentObjective(manager.Tracked.Quest.id);
            return;
        }

        // Quest dau chuoi = quest chua lam va khong la nextQuestId cua quest nao
        var nextIds = new HashSet<string>();
        foreach (var quest in QuestDatabase.All)
        {
            if (!string.IsNullOrEmpty(quest.nextQuestId))
                nextIds.Add(quest.nextQuestId);
        }

        foreach (var quest in QuestDatabase.All)
        {
            if (!nextIds.Contains(quest.id) && manager.GetState(quest.id) == QuestState.NotStarted)
            {
                manager.StartQuest(quest);
                return;
            }
        }
    }
#endif

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("QuestTrackerUI_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 52; // tren GuideHUD (50), duoi tui do (60)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BuildTracker(canvasGO.transform);
        BuildBanner(canvasGO.transform);
    }

    private void BuildTracker(Transform root)
    {
        var panel = CreateImage("QuestTracker", root, null, PanelColor);
        trackerRect = panel.rectTransform;
        trackerRect.anchorMin = trackerRect.anchorMax = new Vector2(1f, 1f);
        trackerRect.pivot = new Vector2(1f, 1f);
        trackerRect.anchoredPosition = new Vector2(-32f, -32f);
        trackerRect.sizeDelta = new Vector2(500f, 0f);

        trackerGroup = panel.gameObject.AddComponent<CanvasGroup>();
        trackerGroup.alpha = 0f;
        trackerGroup.blocksRaycasts = false;
        trackerGroup.interactable = false;

        var layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 14, 18);
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        trackerHeader = CreateText("Header", panel.transform, 20, Gold, TextAnchor.UpperLeft);
        trackerHeader.fontStyle = FontStyle.Bold;

        trackerTitle = CreateText("Title", panel.transform, 28, Color.white, TextAnchor.UpperLeft);
        trackerTitle.fontStyle = FontStyle.Bold;

        for (int i = 0; i < MaxLines; i++)
        {
            var line = CreateText("Objective_" + i, panel.transform, 23, Color.white, TextAnchor.UpperLeft);
            line.gameObject.SetActive(false);
            objectiveLines.Add(line);
        }
    }

    private void BuildBanner(Transform root)
    {
        var plaque = CreateImage("QuestBanner", root, TetUISprites.Plaque, Color.white);
        plaque.type = Image.Type.Sliced;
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

    private static void PlaceRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(48f, top - height);
        rect.offsetMax = new Vector2(-48f, top);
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
