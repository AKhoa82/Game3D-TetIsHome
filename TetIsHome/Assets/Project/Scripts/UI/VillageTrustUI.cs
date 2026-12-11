using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Thanh "Niem tin cua lang" goc tren phai (ben trai icon nhiem vu bao li xi).
/// Thanh chay dan khi diem doi, mau theo muc (Xa cach / Than quen / Gan bo),
/// co vach o cac nguong ket thuc, va chu "+10 Niem tin" bay len moi lan doi diem.
/// Chi hien o map choi, an khi mo tui do / cai dat. Tu tao khi game chay.
/// </summary>
public class VillageTrustUI : MonoBehaviour
{
    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [SerializeField] private float fadeSeconds = 0.25f;
    [SerializeField] private float barSpeed = 0.6f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelBack = new Color(0.05f, 0.03f, 0.02f, 0.5f);
    private static readonly Color PanelOutline = new Color(1f, 0.85f, 0.42f, 0.35f);
    private static readonly Color TrackColor = new Color(0.18f, 0.03f, 0.02f, 0.9f);
    private static readonly Color LowColor = new Color(0.90f, 0.38f, 0.26f, 1f);
    private static readonly Color MediumColor = new Color(1f, 0.80f, 0.36f, 1f);
    private static readonly Color HighColor = new Color(0.56f, 0.86f, 0.36f, 1f);
    private const string GainColor = "#9FF28C";
    private const string LossColor = "#FF8C73";

    // Ben trai icon nhiem vu (QuestTrackerUI: le 36, icon 84)
    private const float RightOffset = 36f + 84f + 18f;
    private const float PanelWidth = 330f;
    private const float PanelHeight = 84f;
    private const float BarLeft = 64f;
    private const float BarRight = 18f;

    private CanvasGroup group;
    private Text titleText;
    private Text valueText;
    private Text tierText;
    private RectTransform fill;
    private Image fillImage;
    private RectTransform panel;
    private Text popupText;
    private CanvasGroup popupGroup;
    private Coroutine popupRoutine;

    private float shownFraction = -1f;
    private float flash;
    private bool inGameplayScene;
    // Diem doi luc thanh dang an (vd giup NPC trong hoi thoai): de danh, dong hoi thoai moi bao
    private int pendingDelta;
    private string pendingReason;
    private VillageTrustManager trust;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<VillageTrustUI>() != null)
            return;

        new GameObject("VillageTrustUI").AddComponent<VillageTrustUI>();
    }

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);

        if (font == null)
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildUI();
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private void Start()
    {
        trust = VillageTrustManager.Instance;
        trust.OnChanged += HandleChanged;
        Refresh(true);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (trust != null)
            trust.OnChanged -= HandleChanged;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            inGameplayScene = GameProgress.SceneHasPlayer(scene);
    }

    // ------------------------------------------------------------------ cap nhat

    private void HandleChanged(int value, int delta, string reason)
    {
        Refresh(delta == 0);

        if (delta == 0)
            return;

        // Thanh dang an (hoi thoai / tui do dang mo): gop lai, hien khi thanh hien ra
        pendingReason = pendingDelta == 0 ? reason : null; // nhieu nguon cung luc thi chi ghi tong
        pendingDelta += delta;
    }

    private void FlushPending()
    {
        if (pendingDelta == 0)
            return;

        flash = 1f;
        ShowPopup(pendingDelta, pendingReason);
        pendingDelta = 0;
        pendingReason = null;
    }

    private void Refresh(bool instant)
    {
        if (trust == null)
            return;

        int value = trust.Value;
        var tier = trust.Tier;

        valueText.text = value + "<size=15><color=#FFFFFF88>/" + VillageTrustManager.MaxValue + "</color></size>";

        Color tierColor = tier == VillageTrustTier.High ? HighColor
            : tier == VillageTrustTier.Medium ? MediumColor : LowColor;
        fillImage.color = tierColor;

        // Muc hien tai + con bao nhieu diem de len muc tiep theo
        string hint = tier == VillageTrustTier.Low
            ? "thêm " + (trust.MediumThreshold - value) + " để Thân quen"
            : tier == VillageTrustTier.Medium
                ? "thêm " + (trust.HighThreshold - value) + " để Gắn bó"
                : "cả làng quý mến bạn";
        tierText.text = "<color=#" + ColorUtility.ToHtmlStringRGB(tierColor) + "><b>" +
                        VillageTrustManager.TierLabel(tier) + "</b></color>  <color=#FFFFFF99>· " + hint + "</color>";

        if (instant)
        {
            shownFraction = trust.Normalized;
            ApplyFill();
        }
    }

    private void Update()
    {
        bool visible = inGameplayScene && !UIState.IsMenuOpen;
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, step);

        if (trust == null)
            return;

        // Thanh da hien han -> bao diem vua doi (ke ca doi luc dang noi chuyen)
        if (visible && group.alpha > 0.9f)
            FlushPending();

        // Thanh chay dan toi gia tri moi
        float target = trust.Normalized;
        if (!Mathf.Approximately(shownFraction, target))
        {
            shownFraction = Mathf.MoveTowards(shownFraction, target, Time.unscaledDeltaTime * barSpeed);
            ApplyFill();
        }

        // Nhay sang nhe khi vua doi diem
        flash = Mathf.Max(0f, flash - Time.unscaledDeltaTime * 1.5f);
        float s = 1f + Mathf.Sin(flash * Mathf.PI) * 0.05f;
        panel.localScale = new Vector3(s, s, 1f);
    }

    private void ApplyFill()
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(shownFraction), 1f);
    }

    // ------------------------------------------------------------------ chu bay len

    private void ShowPopup(int delta, string reason)
    {
        popupText.text = (delta > 0
                             ? "<color=" + GainColor + ">+" + delta + " Niềm tin</color>"
                             : "<color=" + LossColor + ">" + delta + " Niềm tin</color>") +
                         (string.IsNullOrEmpty(reason) ? "" : "  <size=16><color=#FFFFFFCC>· " + reason + "</color></size>");

        if (popupRoutine != null)
            StopCoroutine(popupRoutine);
        if (isActiveAndEnabled)
            popupRoutine = StartCoroutine(PlayPopup());
    }

    private IEnumerator PlayPopup()
    {
        var rect = (RectTransform)popupText.transform;
        const float duration = 1.6f;
        float t = 0f;

        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = t / duration;
            rect.anchoredPosition = new Vector2(0f, -PanelHeight - 6f + k * 22f);
            popupGroup.alpha = k < 0.15f ? k / 0.15f : 1f - Mathf.Clamp01((k - 0.6f) / 0.4f);
            yield return null;
        }

        popupGroup.alpha = 0f;
        popupRoutine = null;
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("VillageTrust_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51; // tren GuideHUD (50), duoi icon nhiem vu (52)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var holder = new GameObject("VillageTrust", typeof(RectTransform));
        holder.transform.SetParent(canvasGO.transform, false);
        var holderRect = (RectTransform)holder.transform;
        holderRect.anchorMin = holderRect.anchorMax = new Vector2(1f, 1f);
        holderRect.pivot = new Vector2(1f, 1f);
        holderRect.anchoredPosition = new Vector2(-RightOffset, -36f);
        holderRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        group = holder.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        // Khung nen (phong to quanh tam khi nhay sang)
        var back = CreateImage("Panel", holder.transform, TetUIIcons.RoundRect, PanelBack);
        back.type = Image.Type.Sliced;
        panel = back.rectTransform;
        Stretch(panel);
        var outline = CreateImage("Outline", panel, TetUIIcons.RoundRectOutline, PanelOutline);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        // Hoa mai ben trai
        var mai = CreateImage("Mai", panel, TetUISprites.MaiFlower, Color.white);
        Place(mai.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(42f, 42f));

        titleText = CreateText("Title", panel, 16, Gold, TextAnchor.MiddleLeft);
        titleText.fontStyle = FontStyle.Bold;
        titleText.text = "NIỀM TIN CỦA LÀNG";
        PlaceRow(titleText.rectTransform, -9f, 22f);

        valueText = CreateText("Value", panel, 19, Color.white, TextAnchor.MiddleRight);
        valueText.fontStyle = FontStyle.Bold;
        PlaceRow(valueText.rectTransform, -8f, 24f);

        // Thanh diem
        var track = CreateImage("Track", panel, TetUIIcons.RoundRect, TrackColor);
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 2.6f;
        PlaceRow(track.rectTransform, -38f, 14f);

        fillImage = CreateImage("Fill", track.rectTransform, TetUIIcons.RoundRect, MediumColor);
        fillImage.type = Image.Type.Sliced;
        fillImage.pixelsPerUnitMultiplier = 2.6f;
        fill = fillImage.rectTransform;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;

        tierText = CreateText("Tier", panel, 15, Color.white, TextAnchor.MiddleLeft);
        PlaceRow(tierText.rectTransform, -56f, 20f);

        // Vach o nguong Than quen / Gan bo
        AddTick(track.rectTransform, VillageTrustManager.Instance.MediumThreshold);
        AddTick(track.rectTransform, VillageTrustManager.Instance.HighThreshold);

        // Chu "+10 Niem tin" ben duoi khung
        popupText = CreateText("Popup", holder.transform, 20, Color.white, TextAnchor.MiddleRight);
        popupText.fontStyle = FontStyle.Bold;
        popupText.horizontalOverflow = HorizontalWrapMode.Overflow; // ly do dai thi tran sang trai, khong xuong dong
        var popupRect = popupText.rectTransform;
        popupRect.anchorMin = popupRect.anchorMax = new Vector2(1f, 1f);
        popupRect.pivot = new Vector2(1f, 1f);
        popupRect.sizeDelta = new Vector2(PanelWidth, 28f);
        popupRect.anchoredPosition = new Vector2(0f, -PanelHeight - 6f);
        popupGroup = popupText.gameObject.AddComponent<CanvasGroup>();
        popupGroup.alpha = 0f;
    }

    private void AddTick(RectTransform track, int threshold)
    {
        float x = Mathf.InverseLerp(VillageTrustManager.MinValue, VillageTrustManager.MaxValue, threshold);
        var tick = CreateImage("Tick_" + threshold, track, null, new Color(1f, 1f, 1f, 0.55f));
        var rect = tick.rectTransform;
        rect.anchorMin = new Vector2(x, -0.2f);
        rect.anchorMax = new Vector2(x, 1.2f);
        rect.sizeDelta = new Vector2(2f, 0f);
        rect.anchoredPosition = Vector2.zero;
    }

    // ------------------------------------------------------------------ helper

    /// <summary>Dong ngang tu ben phai hoa mai toi mep phai, bam mep tren.</summary>
    private static void PlaceRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(BarLeft, top - height);
        rect.offsetMax = new Vector2(-BarRight, top);
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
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
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;

        var shadow = go.GetComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }
}
