using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mot cau thoai / loi dan hien o phu de.
/// De trong speaker = loi noi tam cua nhan vat (hien chu nghieng).
/// </summary>
[Serializable]
public class GuideLine
{
    public string speaker;
    [TextArea(2, 4)] public string text;
    [Min(0.5f)] public float duration = 3.5f;

    public GuideLine() { }

    public GuideLine(string speaker, string text, float duration = 3.5f)
    {
        this.speaker = speaker;
        this.text = text;
        this.duration = duration;
    }
}

/// <summary>
/// HUD huong dan dung chung: phu de / loi dan, goi y dieu khien (tutorial),
/// muc tieu hien tai va goi y tuong tac [E].
/// Tu tao Canvas khi chay, khong can prefab. Goi qua GuideHUD.Instance.
/// </summary>
public class GuideHUD : MonoBehaviour
{
    private static GuideHUD instance;

    public static GuideHUD Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<GuideHUD>();
                if (instance == null)
                    instance = new GameObject("GuideHUD").AddComponent<GuideHUD>();
            }

            return instance;
        }
    }

    public const string KeyColor = "#FFD86B";

    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [Header("Hien thi")]
    [SerializeField] private string objectiveTitle = "MỤC TIÊU";
    [SerializeField] private float fadeSeconds = 0.25f;
    [SerializeField] private float gapBetweenLines = 0.15f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelColor = new Color(0.05f, 0.03f, 0.02f, 0.55f);
    private static readonly Color HintDoneColor = new Color(0.62f, 0.95f, 0.55f, 1f);

    private readonly Queue<GuideLine> subtitleQueue = new Queue<GuideLine>();
    private readonly Dictionary<CanvasGroup, float> targetAlpha = new Dictionary<CanvasGroup, float>();

    private CanvasGroup subtitleGroup;
    private Text subtitleSpeaker;
    private Text subtitleBody;

    private CanvasGroup hintGroup;
    private Text hintText;

    private CanvasGroup objectiveGroup;
    private Text objectiveText;

    private CanvasGroup promptGroup;
    private Text promptText;
    private object promptOwner;

    private Coroutine subtitleRoutine;
    private Coroutine hintRoutine;

    public bool IsShowingSubtitle => subtitleRoutine != null;
    public string CurrentObjective { get; private set; } = "";

    // ------------------------------------------------------------------ setup

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildUI();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void Update()
    {
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;

        foreach (var pair in targetAlpha)
        {
            if (pair.Key != null)
                pair.Key.alpha = Mathf.MoveTowards(pair.Key.alpha, pair.Value, step);
        }
    }

    // ------------------------------------------------------------------ phu de

    public void ShowSubtitle(GuideLine line)
    {
        if (line == null || string.IsNullOrEmpty(line.text))
            return;

        subtitleQueue.Enqueue(line);

        if (subtitleRoutine == null)
            subtitleRoutine = StartCoroutine(PlaySubtitles());
    }

    public void PlayLines(IEnumerable<GuideLine> lines)
    {
        if (lines == null)
            return;

        foreach (var line in lines)
            ShowSubtitle(line);
    }

    public void ClearSubtitles()
    {
        subtitleQueue.Clear();

        if (subtitleRoutine != null)
        {
            StopCoroutine(subtitleRoutine);
            subtitleRoutine = null;
        }

        SetVisible(subtitleGroup, false);
    }

    private IEnumerator PlaySubtitles()
    {
        while (subtitleQueue.Count > 0)
        {
            var line = subtitleQueue.Dequeue();
            bool isThought = string.IsNullOrEmpty(line.speaker);

            // {ten} trong cau thoai = ten nguoi choi
            string body = PlayerProfile.Format(line.text);
            subtitleSpeaker.text = isThought ? "" : PlayerProfile.Format(line.speaker);
            subtitleBody.text = isThought ? "<i>" + body + "</i>" : body;

            SetVisible(subtitleGroup, true);
            yield return new WaitForSeconds(line.duration);

            if (subtitleQueue.Count > 0)
            {
                SetVisible(subtitleGroup, false);
                yield return new WaitForSeconds(Mathf.Max(fadeSeconds, gapBetweenLines));
            }
        }

        SetVisible(subtitleGroup, false);
        subtitleRoutine = null;
    }

    // ------------------------------------------------------------------ goi y tutorial

    public void ShowHint(string richText)
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }

        hintText.color = Color.white;
        hintText.text = richText;
        SetVisible(hintGroup, true);
    }

    /// <summary>Danh dau goi y da hoan thanh (doi mau) roi tu an.</summary>
    public void CompleteHint(float hideAfter = 0.9f)
    {
        if (hintRoutine != null)
            StopCoroutine(hintRoutine);

        hintRoutine = StartCoroutine(CompleteHintRoutine(hideAfter));
    }

    public void HideHint()
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }

        SetVisible(hintGroup, false);
    }

    private IEnumerator CompleteHintRoutine(float hideAfter)
    {
        hintText.color = HintDoneColor;
        yield return new WaitForSeconds(hideAfter);
        SetVisible(hintGroup, false);
        hintRoutine = null;
    }

    // ------------------------------------------------------------------ muc tieu

    public void SetObjective(string text)
    {
        CurrentObjective = text ?? "";
        objectiveText.text = CurrentObjective;
        SetVisible(objectiveGroup, !string.IsNullOrEmpty(CurrentObjective));

        if (!string.IsNullOrEmpty(CurrentObjective))
            StartCoroutine(PulseObjective());
    }

    private IEnumerator PulseObjective()
    {
        var rect = (RectTransform)objectiveGroup.transform;
        float t = 0f;

        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            float s = 1f + Mathf.Sin(Mathf.Clamp01(t / 0.45f) * Mathf.PI) * 0.06f;
            rect.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        rect.localScale = Vector3.one;
    }

    // ------------------------------------------------------------------ goi y tuong tac

    /// <summary>Hien goi y [E]. owner dung de tranh vat nay xoa goi y cua vat khac.</summary>
    public void SetPrompt(object owner, string richText)
    {
        promptOwner = owner;
        promptText.text = richText;
        SetVisible(promptGroup, true);
    }

    public void ClearPrompt(object owner)
    {
        if (promptOwner != owner)
            return;

        promptOwner = null;
        SetVisible(promptGroup, false);
    }

    // ------------------------------------------------------------------ dung UI

    private void SetVisible(CanvasGroup group, bool visible)
    {
        if (group != null)
            targetAlpha[group] = visible ? 1f : 0f;
    }

    private void BuildUI()
    {
        var canvasGO = new GameObject("GuideHUD_Canvas");
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = canvasGO.transform;

        // Muc tieu - goc tren trai, ngay duoi khung Mau / The luc / Tien (PlayerStatusHUD)
        objectiveGroup = CreatePanel("Objective", root,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -(PlayerStatusHUD.BottomFromTop + 14f)),
            new Vector2(560f, 92f));
        var title = CreateText("Title", objectiveGroup.transform, 20, Gold, TextAnchor.UpperLeft,
            new Vector2(20f, -10f), new Vector2(-20f, -10f), 28f);
        title.text = objectiveTitle;
        title.fontStyle = FontStyle.Bold;
        objectiveText = CreateText("Body", objectiveGroup.transform, 27, Color.white, TextAnchor.UpperLeft,
            new Vector2(20f, -40f), new Vector2(-20f, -8f), 44f);

        // Goi y dieu khien - giua phia tren
        hintGroup = CreatePanel("Hint", root,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(760f, 74f));
        hintText = CreateText("Text", hintGroup.transform, 31, Color.white, TextAnchor.MiddleCenter,
            new Vector2(16f, 0f), new Vector2(-16f, 0f), 0f);

        // Goi y tuong tac - tren phu de
        promptGroup = CreatePanel("Prompt", root,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 270f), new Vector2(620f, 58f));
        promptText = CreateText("Text", promptGroup.transform, 27, Color.white, TextAnchor.MiddleCenter,
            new Vector2(12f, 0f), new Vector2(-12f, 0f), 0f);

        // Phu de - duoi cung
        subtitleGroup = CreatePanel("Subtitle", root,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1280f, 170f));
        subtitleSpeaker = CreateText("Speaker", subtitleGroup.transform, 27, Gold, TextAnchor.UpperCenter,
            new Vector2(30f, -14f), new Vector2(-30f, -14f), 34f);
        subtitleSpeaker.fontStyle = FontStyle.Bold;
        subtitleBody = CreateText("Body", subtitleGroup.transform, 33, Color.white, TextAnchor.MiddleCenter,
            new Vector2(40f, -44f), new Vector2(-40f, -12f), 0f);
        // Body chiem phan con lai cua panel
        var bodyRect = subtitleBody.rectTransform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.offsetMin = new Vector2(40f, 12f);
        bodyRect.offsetMax = new Vector2(-40f, -46f);
    }

    private CanvasGroup CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        go.GetComponent<Image>().color = PanelColor;

        var group = go.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        targetAlpha[group] = 0f;
        return group;
    }

    /// <summary>
    /// height &gt; 0: text bam mep tren voi chieu cao co dinh.
    /// height = 0: text phu toan bo panel (tru le).
    /// </summary>
    private Text CreateText(string name, Transform parent, int size, Color color, TextAnchor alignment,
        Vector2 offsetLeftTop, Vector2 offsetRightTop, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
        go.transform.SetParent(parent, false);

        var rect = (RectTransform)go.transform;
        if (height > 0f)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.offsetMin = new Vector2(offsetLeftTop.x, offsetLeftTop.y - height);
            rect.offsetMax = new Vector2(offsetRightTop.x, offsetLeftTop.y);
        }
        else
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(offsetLeftTop.x, 0f);
            rect.offsetMax = new Vector2(offsetRightTop.x, 0f);
        }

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
