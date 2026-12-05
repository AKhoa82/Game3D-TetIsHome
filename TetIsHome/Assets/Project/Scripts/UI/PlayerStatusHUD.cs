using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HUD chi so Player o goc tren ben trai (thay o debug GAME SESSION cu): ten nhan vat, thanh Mau, thanh The luc va so tien.
/// Doc tu GameSession moi frame (khong can su kien). Phong cach giong thanh Niem Tin:
/// khung toi vien vang mo, thanh bo goc. Mat mau: phan vua mat hien vet sang roi rut dan,
/// khung nhay do; mau thap (&lt;= 25%) thi thanh mau va trai tim dap nhe.
/// Chi hien o map choi (co Player) va an khi mo tui do / hoi thoai / tam dung.
/// </summary>
public class PlayerStatusHUD : MonoBehaviour
{
    public static PlayerStatusHUD Instance { get; private set; }

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelBack = new Color(0.05f, 0.03f, 0.02f, 0.5f);
    private static readonly Color PanelOutline = new Color(1f, 0.85f, 0.42f, 0.35f);
    private static readonly Color DamageOutline = new Color(1f, 0.25f, 0.18f, 0.95f);
    private static readonly Color TrackColor = new Color(0.18f, 0.03f, 0.02f, 0.9f);
    private static readonly Color HealthColor = new Color(0.90f, 0.20f, 0.16f, 1f);
    private static readonly Color HealthLowColor = new Color(1f, 0.45f, 0.30f, 1f);
    private static readonly Color HealthTrailColor = new Color(1f, 0.88f, 0.70f, 0.85f);
    private static readonly Color StaminaColor = new Color(1f, 0.78f, 0.25f, 1f);
    private static readonly Color StaminaEmptyColor = new Color(0.75f, 0.55f, 0.30f, 1f);
    private static readonly Color StaminaTrailColor = new Color(1f, 0.95f, 0.75f, 0.6f);

    public const float Margin = 32f;
    private const float PanelWidth = 320f;
    public const float PanelHeight = 156f;

    /// <summary>Khoang tu mep tren man hinh toi duoi khung (GuideHUD dat khung Muc tieu ngay ben duoi).</summary>
    public const float BottomFromTop = Margin + PanelHeight;
    private const float BarLeft = 50f;
    private const float BarRight = 76f;
    private const float LowHealthFraction = 0.25f;
    private const float TrailDelay = 0.45f;

    [SerializeField] private Font font;
    [SerializeField] private float fadeSeconds = 0.2f;

    private CanvasGroup group;
    private RectTransform panel;
    private Image outline;
    private Bar health;
    private Bar stamina;
    private RectTransform heartIcon;
    private Image heartImage;
    private Text nameText;
    private Text coinsText;
    private RectTransform coinsRect;

    private bool inGameplayScene;
    private int lastHealth = -1;
    private int lastCoins = -1;
    private float damageFlash;
    private float coinPop;

    /// <summary>Mot thanh chi so: nen, vet (phan vua mat), phan dang co va chu so.</summary>
    private class Bar
    {
        public RectTransform fill;
        public Image fillImage;
        public RectTransform trail;
        public Text value;
        public float shown = -1f;
        public float trailShown = -1f;
        public float trailHoldUntil;

        public void Set(float target, bool instant)
        {
            target = Mathf.Clamp01(target);

            if (instant || shown < 0f)
            {
                shown = trailShown = target;
                trailHoldUntil = 0f;
            }
            else
            {
                // Giam: thanh chinh tut nhanh, vet sang dung lai mot chut roi rut theo
                if (target < shown - 0.0001f && trailShown <= shown + 0.0001f)
                    trailHoldUntil = Time.unscaledTime + TrailDelay;

                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.5f);

                if (shown > trailShown)
                    trailShown = shown;
                else if (Time.unscaledTime >= trailHoldUntil)
                    trailShown = Mathf.MoveTowards(trailShown, shown, Time.unscaledDeltaTime * 0.8f);
            }

            fill.anchorMax = new Vector2(shown, 1f);
            trail.anchorMax = new Vector2(trailShown, 1f);
        }
    }

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindFirstObjectByType<PlayerStatusHUD>() != null)
            return;

        new GameObject("PlayerStatusHUD").AddComponent<PlayerStatusHUD>();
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
        inGameplayScene = GameProgress.SceneHasPlayer(SceneManager.GetActiveScene());
        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayerProfile.NameChanged += OnNameChanged;
        OnNameChanged(PlayerProfile.Name);
    }

    private void OnNameChanged(string playerName)
    {
        nameText.text = playerName;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        SceneManager.sceneLoaded -= OnSceneLoaded;
        PlayerProfile.NameChanged -= OnNameChanged;
        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;

        inGameplayScene = GameProgress.SceneHasPlayer(scene);
        OnNameChanged(PlayerProfile.Name);

        // Vao map moi: hien ngay dung chi so, khong chay hieu ung mat mau
        lastHealth = -1;
        lastCoins = -1;
        health.shown = stamina.shown = -1f;
    }

    // ------------------------------------------------------------------ cap nhat

    private void Update()
    {
        bool visible = inGameplayScene && !UIState.IsMenuOpen;
        float step = fadeSeconds <= 0f ? 1f : Time.unscaledDeltaTime / fadeSeconds;
        group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, step);

        if (!inGameplayScene)
            return;

        var session = GameSession.Instance;
        UpdateHealth(session);
        UpdateStamina(session);
        UpdateCoins(session);

        // Khung nhay do khi vua mat mau
        damageFlash = Mathf.MoveTowards(damageFlash, 0f, Time.unscaledDeltaTime * 2.2f);
        outline.color = Color.Lerp(PanelOutline, DamageOutline, damageFlash);
        float shake = damageFlash > 0f ? Mathf.Sin(Time.unscaledTime * 60f) * 4f * damageFlash : 0f;
        panel.anchoredPosition = new Vector2(shake, 0f);
    }

    private void UpdateHealth(GameSession session)
    {
        int max = Mathf.Max(1, session.MaxHealth);
        int value = session.Health;
        bool first = lastHealth < 0;

        if (!first && value < lastHealth)
            damageFlash = 1f;
        lastHealth = value;

        float fraction = (float)value / max;
        health.Set(fraction, first);
        health.value.text = value + "/" + max;

        // Mau thap: thanh mau va trai tim dap theo nhip
        bool low = value > 0 && fraction <= LowHealthFraction;
        float beat = low ? Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f)), 6f) : 0f;
        health.fillImage.color = Color.Lerp(HealthColor, HealthLowColor, beat);
        heartIcon.localScale = Vector3.one * (1f + 0.22f * beat);
        heartImage.color = Color.Lerp(HealthColor, HealthLowColor, beat);
        health.value.color = low ? HealthLowColor : Color.white;
    }

    private void UpdateStamina(GameSession session)
    {
        int max = Mathf.Max(1, session.MaxStamina);
        int value = session.Stamina;
        float fraction = (float)value / max;

        stamina.Set(fraction, stamina.shown < 0f);
        stamina.value.text = value + "/" + max;
        stamina.fillImage.color = Color.Lerp(StaminaEmptyColor, StaminaColor, Mathf.Clamp01(fraction * 3f));
    }

    private void UpdateCoins(GameSession session)
    {
        int coins = session.Coins;
        if (coins != lastCoins)
        {
            if (lastCoins >= 0)
                coinPop = 1f;
            lastCoins = coins;
            coinsText.text = coins.ToString("N0").Replace(',', '.') + " xu";
        }

        coinPop = Mathf.MoveTowards(coinPop, 0f, Time.unscaledDeltaTime * 3f);
        coinsRect.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(coinPop * Mathf.PI));
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("PlayerStatus_Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 51; // cung lop voi thanh Niem Tin, duoi icon nhiem vu (52)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var holder = new GameObject("PlayerStatus", typeof(RectTransform));
        holder.transform.SetParent(canvasGO.transform, false);
        var holderRect = (RectTransform)holder.transform;
        holderRect.anchorMin = holderRect.anchorMax = new Vector2(0f, 1f);
        holderRect.pivot = new Vector2(0f, 1f);
        holderRect.anchoredPosition = new Vector2(Margin, -Margin);
        holderRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        group = holder.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var back = CreateImage("Panel", holder.transform, TetUIIcons.RoundRect, PanelBack);
        back.type = Image.Type.Sliced;
        panel = back.rectTransform;
        Stretch(panel);
        outline = CreateImage("Outline", panel, TetUIIcons.RoundRectOutline, PanelOutline);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        // Hang 1: Ten nhan vat (hoa mai + ten), gach chan vang mo
        CreateIcon(panel, TetUISprites.MaiFlower, Color.white, -26f, 30f);
        nameText = CreateText("Name", panel, 23, Gold, TextAnchor.MiddleLeft);
        nameText.fontStyle = FontStyle.Bold;
        nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
        var nameRect = nameText.rectTransform;
        nameRect.anchorMin = nameRect.anchorMax = new Vector2(0f, 1f);
        nameRect.pivot = new Vector2(0f, 0.5f);
        nameRect.anchoredPosition = new Vector2(BarLeft, -26f);
        nameRect.sizeDelta = new Vector2(PanelWidth - BarLeft - 14f, 30f);

        var divider = CreateImage("Divider", panel, null, new Color(1f, 0.85f, 0.42f, 0.25f));
        var dividerRect = divider.rectTransform;
        dividerRect.anchorMin = new Vector2(0f, 1f);
        dividerRect.anchorMax = new Vector2(1f, 1f);
        dividerRect.offsetMin = new Vector2(14f, -46f);
        dividerRect.offsetMax = new Vector2(-14f, -45f);

        // Hang 2: Mau
        var heart = CreateIcon(panel, TetUIIcons.Heart, HealthColor, -64f, 30f);
        heartIcon = heart.rectTransform;
        heartImage = heart;
        health = CreateBar(panel, -64f, HealthColor, HealthTrailColor);

        // Hang 3: The luc
        CreateIcon(panel, TetUIIcons.Bolt, StaminaColor, -98f, 28f);
        stamina = CreateBar(panel, -98f, StaminaColor, StaminaTrailColor);

        // Hang 4: Tien (dong xu vang)
        var coin = CreateIcon(panel, TetUIIcons.Dot, Gold, -132f, 24f);
        var coinRing = CreateImage("Ring", coin.rectTransform, TetUISprites.Ring, new Color(0.55f, 0.32f, 0.05f, 1f));
        Stretch(coinRing.rectTransform);
        var coinCenter = CreateImage("Center", coin.rectTransform, TetUIIcons.Dot, new Color(1f, 0.93f, 0.62f, 1f));
        coinCenter.rectTransform.anchorMin = coinCenter.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        coinCenter.rectTransform.sizeDelta = new Vector2(9f, 9f);

        coinsText = CreateText("Coins", panel, 20, Gold, TextAnchor.MiddleLeft);
        coinsText.fontStyle = FontStyle.Bold;
        coinsRect = coinsText.rectTransform;
        coinsRect.anchorMin = coinsRect.anchorMax = new Vector2(0f, 1f);
        coinsRect.pivot = new Vector2(0f, 0.5f);
        coinsRect.anchoredPosition = new Vector2(BarLeft, -132f);
        coinsRect.sizeDelta = new Vector2(PanelWidth - BarLeft - 14f, 26f);
    }

    /// <summary>Icon can giua o cot ben trai, tam o do cao y (tinh tu mep tren).</summary>
    private Image CreateIcon(RectTransform parent, Sprite sprite, Color color, float y, float size)
    {
        var icon = CreateImage("Icon", parent, sprite, color);
        var rect = icon.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(27f, y);
        rect.sizeDelta = new Vector2(size, size);
        return icon;
    }

    /// <summary>Thanh chi so tu BarLeft toi truoc cot so, tam o do cao y.</summary>
    private Bar CreateBar(RectTransform parent, float y, Color fillColor, Color trailColor)
    {
        var track = CreateImage("Track", parent, TetUIIcons.RoundRect, TrackColor);
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 2.6f;
        var trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(0f, 1f);
        trackRect.anchorMax = new Vector2(1f, 1f);
        trackRect.pivot = new Vector2(0.5f, 0.5f);
        trackRect.offsetMin = new Vector2(BarLeft, y - 8f);
        trackRect.offsetMax = new Vector2(-BarRight, y + 8f);

        var trail = CreateImage("Trail", trackRect, TetUIIcons.RoundRect, trailColor);
        trail.type = Image.Type.Sliced;
        trail.pixelsPerUnitMultiplier = 2.6f;
        var trailRect = trail.rectTransform;
        trailRect.anchorMin = Vector2.zero;
        trailRect.anchorMax = new Vector2(1f, 1f);
        trailRect.offsetMin = trailRect.offsetMax = Vector2.zero;

        var fill = CreateImage("Fill", trackRect, TetUIIcons.RoundRect, fillColor);
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 2.6f;
        var fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;

        var value = CreateText("Value", parent, 17, Color.white, TextAnchor.MiddleRight);
        value.fontStyle = FontStyle.Bold;
        var valueRect = value.rectTransform;
        valueRect.anchorMin = valueRect.anchorMax = new Vector2(1f, 1f);
        valueRect.pivot = new Vector2(1f, 0.5f);
        valueRect.anchoredPosition = new Vector2(-12f, y);
        valueRect.sizeDelta = new Vector2(BarRight - 18f, 24f);
        value.horizontalOverflow = HorizontalWrapMode.Overflow;

        return new Bar { fill = fillRect, fillImage = fill, trail = trailRect, value = value };
    }

    // ------------------------------------------------------------------ helper

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text CreateText(string name, Transform parent, int size, Color color, TextAnchor alignment)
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
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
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
