using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Dong ho goc tren phai (duoi thanh Niem Tin): "28 Tết · 07:30 · Sáng".
/// Chu lon giua man hinh khi sang ngay moi / bat dau dem giao thua,
/// va man den khi chuyen ngay. Chi hien o map choi. Tu tao khi game chay.
/// </summary>
public partial class DayNightHUD : MonoBehaviour
{
    [SerializeField] private Font font;
    [SerializeField] private float fadeSeconds = 0.25f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelBack = new Color(0.05f, 0.03f, 0.02f, 0.5f);
    private static readonly Color PanelOutline = new Color(1f, 0.85f, 0.42f, 0.35f);

    // Cung le phai voi VillageTrustUI, nam ngay duoi khung Niem Tin (84) + chu bay len (34)
    private const float RightOffset = 36f + 84f + 18f;
    private const float Top = 36f + 84f + 40f;
    private const float PanelWidth = 230f;
    private const float PanelHeight = 40f;

    private CanvasGroup group;
    private Text clockText;
    private Image fadeImage;
    private Text bannerTitle;
    private Text bannerSubtitle;
    private CanvasGroup bannerGroup;
    private Coroutine bannerRoutine;

    private DayNightManager clock;
    private bool inGameplayScene;
    private int shownMinute = -1;
    private int shownDay = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindFirstObjectByType<DayNightHUD>() != null)
            return;

        new GameObject("DayNightHUD").AddComponent<DayNightHUD>();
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
        clock = DayNightManager.Instance;
        clock.OnDayStarted += HandleDayStarted;
        clock.OnNewYearsEve += HandleNewYearsEve;
        HookDayEnd();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (clock != null)
        {
            clock.OnDayStarted -= HandleDayStarted;
            clock.OnNewYearsEve -= HandleNewYearsEve;
        }
        UnhookDayEnd();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
            inGameplayScene = GameProgress.SceneHasPlayer(scene);
    }

    private void HandleDayStarted(int day)
    {
        TakeDaySnapshot();
        // Sang ngay moi sau dem (khong phai luc New Game / nap file): ga gay
        if (clock != null && clock.CurrentPhase == DayNightManager.Phase.Sleep)
            ActionSfx.Play(ActionSound.Rooster);
        string subtitle = day == DayNightManager.FirstDay ? "Những ngày cuối năm"
            : day == DayNightManager.LastDay ? "Ngày cuối cùng của năm cũ"
            : "Một ngày mới ở quê";
        // Viec hom nay da lam xong tu truoc -> bao truoc la troi se toi som (DayNightManager doneDayGraceSeconds)
        // (30 Tet khong het ngay som: van doi toi dem giao thua)
        if (clock != null && clock.AutoAdvanceDay && day < DayNightManager.LastDay && clock.IsMilestoneMet(day))
            subtitle = "Việc hôm nay đã xong, trời sẽ tối sớm";
        ShowBanner(DayNightManager.DayLabel(day).ToUpperInvariant(), subtitle);
    }

    private void HandleNewYearsEve()
    {
        ShowBanner("ĐÊM 30 TẾT", "Cả làng chờ đón giao thừa lúc nửa đêm");
    }

    private void Update()
    {
        bool visible = inGameplayScene && !UIState.IsMenuOpen;
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, step);

        if (clock == null)
            return;

        UpdateDayEnd();
        UpdateMarketClosing();
        var c = fadeImage.color;
        c.a = clock.SleepFade;
        fadeImage.color = c;
        fadeImage.enabled = c.a > 0.001f;

        int minute = Mathf.FloorToInt(clock.Minutes);
        if (minute == shownMinute && clock.Day == shownDay)
            return;

        shownMinute = minute;
        shownDay = clock.Day;
        string period = clock.IsNewYearsEve ? "Giao thừa" : DayNightManager.PeriodLabel(minute);
        clockText.text = "<color=#FFD96B><b>" + DayNightManager.DayLabel(shownDay) + "</b></color>" +
                         "  <color=#FFFFFF66>·</color>  " + DayNightManager.ClockLabel(minute) +
                         "  <color=#FFFFFF99><size=15>" + period + "</size></color>";
    }

    // ------------------------------------------------------------------ chu lon giua man hinh

    private void ShowBanner(string title, string subtitle)
    {
        bannerTitle.text = title;
        bannerSubtitle.text = subtitle;
        if (bannerRoutine != null)
            StopCoroutine(bannerRoutine);
        if (isActiveAndEnabled)
            bannerRoutine = StartCoroutine(PlayBanner());
    }

    private IEnumerator PlayBanner()
    {
        // Doi map choi hien len (vd: vua nap game) va man den tan bot
        while (!inGameplayScene || (clock != null && clock.SleepFade > 0.6f))
            yield return null;

        const float duration = 3.2f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = t / duration;
            bannerGroup.alpha = k < 0.2f ? k / 0.2f : 1f - Mathf.Clamp01((k - 0.7f) / 0.3f);
            float s = 1f + (1f - Mathf.Clamp01(k / 0.2f)) * 0.08f;
            bannerTitle.rectTransform.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        bannerGroup.alpha = 0f;
        bannerRoutine = null;
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("DayNight_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Man den luc chuyen ngay (che ca HUD khac)
        var fadeCanvasGO = new GameObject("DayNight_Fade", typeof(Canvas));
        fadeCanvasGO.transform.SetParent(transform, false);
        var fadeCanvas = fadeCanvasGO.GetComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = 200;
        fadeImage = CreateImage("Fade", fadeCanvasGO.transform, null, new Color(0f, 0f, 0f, 0f));
        Stretch(fadeImage.rectTransform);
        fadeImage.enabled = false;

        // Dong ho
        var holder = new GameObject("Clock", typeof(RectTransform));
        holder.transform.SetParent(canvasGO.transform, false);
        var holderRect = (RectTransform)holder.transform;
        holderRect.anchorMin = holderRect.anchorMax = new Vector2(1f, 1f);
        holderRect.pivot = new Vector2(1f, 1f);
        holderRect.anchoredPosition = new Vector2(-RightOffset, -Top);
        holderRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        group = holder.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var back = CreateImage("Panel", holder.transform, TetUIIcons.RoundRect, PanelBack);
        back.type = Image.Type.Sliced;
        Stretch(back.rectTransform);
        var outline = CreateImage("Outline", holder.transform, TetUIIcons.RoundRectOutline, PanelOutline);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        clockText = CreateText("Text", holder.transform, 18, Color.white, TextAnchor.MiddleCenter);
        Stretch(clockText.rectTransform);

        // Chu lon giua man hinh
        var banner = new GameObject("Banner", typeof(RectTransform));
        banner.transform.SetParent(fadeCanvasGO.transform, false);
        var bannerRect = (RectTransform)banner.transform;
        bannerRect.anchorMin = bannerRect.anchorMax = new Vector2(0.5f, 0.72f);
        bannerRect.sizeDelta = new Vector2(1200f, 160f);
        bannerGroup = banner.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        var bannerScaler = fadeCanvasGO.AddComponent<CanvasScaler>();
        bannerScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        bannerScaler.referenceResolution = new Vector2(1920f, 1080f);
        bannerScaler.matchWidthOrHeight = 0.5f;

        bannerTitle = CreateText("Title", banner.transform, 64, Gold, TextAnchor.MiddleCenter);
        bannerTitle.fontStyle = FontStyle.Bold;
        var titleRect = bannerTitle.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 0.4f);
        titleRect.anchorMax = Vector2.one;
        titleRect.offsetMin = titleRect.offsetMax = Vector2.zero;
        bannerTitle.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

        bannerSubtitle = CreateText("Subtitle", banner.transform, 26, new Color(1f, 1f, 1f, 0.9f), TextAnchor.MiddleCenter);
        bannerSubtitle.fontStyle = FontStyle.Italic;
        var subRect = bannerSubtitle.rectTransform;
        subRect.anchorMin = Vector2.zero;
        subRect.anchorMax = new Vector2(1f, 0.4f);
        subRect.offsetMin = subRect.offsetMax = Vector2.zero;
        bannerSubtitle.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);

        BuildDayEndUI(canvasGO.transform, fadeCanvasGO.transform);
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

    private Text CreateText(string name, Transform parent, int size, Color color, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = anchor;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}
