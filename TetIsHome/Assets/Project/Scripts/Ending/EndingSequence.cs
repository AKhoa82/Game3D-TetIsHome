using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Trinh dien mot ket thuc: tieu de -> cac canh -> hoi thoai -> loi ket -> tong ket Niem Tin -> Credits
/// -> nut "Ve man hinh chinh" / "Thoat game". UI tu dung bang code, khong can sua scene.
///
/// - Scene 07_Ending: tu tao khi scene nap xong. Neu scene co object ten "Ending_A" / "Ending_B" / "Ending_C"
///   thi chi bat object cua ket thuc dang chieu. Scene co canh 3D (vd prefab SanDinh) thi bo nen mau, chi phu toi phia duoi.
/// - Chua co scene: EndingManager goi Play() de chieu de len map dang choi (dung thoi gian map).
/// Space / Enter / click: sang canh tiep. Esc: bo qua toi cuoi.
/// </summary>
public class EndingSequence : MonoBehaviour
{
    private const float FadeIn = 0.7f;
    private const float FadeOut = 0.45f;
    private const float BeatHold = 2.8f;
    private const float LineHold = 3f;
    private const float MessageHold = 6f;
    private const float SummaryHold = 5f;
    private const float CreditsSeconds = 14f;

    private static EndingSequence current;

    /// <summary>Dang chieu ket thuc nao (Camera / canh 3D cua scene ket thuc co the doc).</summary>
    public static event Action<EndingType> OnSequenceStarted;
    /// <summary>Chieu xong, hien nut ve menu.</summary>
    public static event Action<EndingType> OnSequenceFinished;

    private EndingSaveData data;
    private EndingDefinition def;
    private Font font;
    private bool overlayMode;
    private bool hasStage;
    private float previousTimeScale = 1f;
    private bool menuOpened;

    private bool advance;
    private bool skipAll;
    private bool acceptInput;
    private float fireworkTimer;
    private bool fireworksOn;

    private Canvas canvas;
    private RectTransform root;
    private Image sky;
    private Image blackout;
    private RectTransform mai;
    private Image maiImage;
    private Image maiGlow;
    private CanvasGroup titleGroup;
    private Text labelText;
    private Text titleText;
    private CanvasGroup captionGroup;
    private Text captionText;
    private CanvasGroup lineGroup;
    private Text speakerText;
    private Text lineText;
    private CanvasGroup messageGroup;
    private Text messageText;
    private CanvasGroup summaryGroup;
    private Text summaryText;
    private RectTransform creditsRoll;
    private CanvasGroup creditsGroup;
    private CanvasGroup buttonsGroup;
    private RectTransform buttonsHolder;
    private Text hintText;
    private RectTransform fireworksLayer;
    private readonly List<TitleMenuButton> buttons = new List<TitleMenuButton>();

    public static bool IsPlaying => current != null;

    // ------------------------------------------------------------------ bat dau

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        current = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void PlayIfEndingSceneOpened()
    {
        // Bam Play thang trong scene 07_Ending (khong qua EndingManager)
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name != EndingManager.EndingSceneName || current != null)
            return;

        var result = EndingManager.Instance.Result ?? EndingManager.Evaluate();
        Create(result, false, scene);
    }

    /// <summary>Chieu ket thuc de len map hien tai (khi chua co scene 07_Ending).</summary>
    public static void Play(EndingSaveData result)
    {
        if (current != null || result == null)
            return;

        Create(result, true, SceneManager.GetActiveScene());
    }

    private static void Create(EndingSaveData result, bool overlay, Scene scene)
    {
        var go = new GameObject("EndingSequence");
        SceneManager.MoveGameObjectToScene(go, scene);
        var sequence = go.AddComponent<EndingSequence>();
        sequence.data = result;
        sequence.overlayMode = overlay;
        sequence.Begin();
    }

    private void Begin()
    {
        current = this;
        def = EndingContent.For(data.ending);
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        ActivateStage(gameObject.scene, data.ending);
        hasStage = !overlayMode && SceneHasVisuals(gameObject.scene);
        if (!overlayMode && data.ending == EndingType.C)
            DimLanterns(gameObject.scene);

        UIState.OpenMenu();
        menuOpened = true;
        if (overlayMode)
        {
            // Dung map lai (Enemy, dong ho...) trong luc chieu
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();

        BuildUI();
        StartCoroutine(Run());
        OnSequenceStarted?.Invoke(data.ending);
    }

    /// <summary>Bat "Ending_X" khop ket thuc, tat 2 cai con lai.</summary>
    private static void ActivateStage(Scene scene, EndingType ending)
    {
        foreach (var rootObject in scene.GetRootGameObjects())
        {
            foreach (var t in rootObject.GetComponentsInChildren<Transform>(true))
            {
                foreach (EndingType type in Enum.GetValues(typeof(EndingType)))
                {
                    if (t.name != "Ending_" + type)
                        continue;
                    t.gameObject.SetActive(type == ending);
                }
            }
        }
    }

    /// <summary>Ket thuc C: "den khong duoc thap day du" - den long khong tu sang, 2/3 den diem tat.</summary>
    private static void DimLanterns(Scene scene)
    {
        int index = 0;
        foreach (var rootObject in scene.GetRootGameObjects())
        {
            // Chay truoc Start cua LanternNightGlow (scene vua nap) nen tat la vo den khong phat sang
            foreach (var glow in rootObject.GetComponentsInChildren<LanternNightGlow>(true))
                glow.enabled = false;

            foreach (var light in rootObject.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional || !IsLantern(light.transform))
                    continue;
                if (index++ % 3 == 0)
                    continue;
                light.enabled = false;
                var night = light.GetComponent<NightLight>();
                if (night != null)
                    night.enabled = false;
            }
        }
    }

    private static bool IsLantern(Transform t)
    {
        for (; t != null; t = t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("lantern") || n.Contains("den long") || n.Contains("denlong"))
                return true;
        }
        return false;
    }

    /// <summary>Scene ket thuc co canh 3D (san dinh...) dang hien khong.</summary>
    private static bool SceneHasVisuals(Scene scene)
    {
        foreach (var rootObject in scene.GetRootGameObjects())
        {
            if (!rootObject.activeInHierarchy)
                continue;
            foreach (var r in rootObject.GetComponentsInChildren<Renderer>(false))
                if (r.enabled) return true;
            if (rootObject.GetComponentInChildren<Terrain>(false) != null)
                return true;
        }

        return false;
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
        if (overlayMode && Time.timeScale == 0f)
            Time.timeScale = previousTimeScale;
        if (menuOpened)
        {
            menuOpened = false;
            UIState.CloseMenu();
        }
    }

    // ------------------------------------------------------------------ dien

    private IEnumerator Run()
    {
        acceptInput = true;

        // Man hinh den sang dan
        yield return Fade(blackout, 1f, 0f, 1.4f, true);

        // Tieu de
        yield return FadeGroup(titleGroup, 1f, 1.2f);
        yield return Hold(3.2f);
        yield return FadeGroup(titleGroup, 0f, FadeOut);

        // Cac canh
        for (int i = 0; i < def.beats.Length; i++)
        {
            if (def.fireworks && i == def.beats.Length - 1)
                fireworksOn = true;
            captionText.text = def.beats[i];
            yield return FadeGroup(captionGroup, 1f, FadeIn);
            yield return Hold(BeatHold);
            yield return FadeGroup(captionGroup, 0f, FadeOut);
        }

        // Hoi thoai
        foreach (var line in def.dialogue)
        {
            speakerText.text = EndingContent.Speaker(line);
            lineText.text = "“" + line.text + "”";
            yield return FadeGroup(lineGroup, 1f, FadeIn);
            yield return Hold(LineHold);
            yield return FadeGroup(lineGroup, 0f, FadeOut);
        }

        // Loi ket
        yield return FadeGroup(messageGroup, 1f, 1.4f);
        yield return Hold(MessageHold);
        yield return FadeGroup(messageGroup, 0f, 0.8f);

        // Tong ket van choi
        summaryText.text = BuildSummary();
        yield return FadeGroup(summaryGroup, 1f, FadeIn);
        yield return Hold(SummaryHold);
        yield return FadeGroup(summaryGroup, 0f, FadeOut);

        // Credits chay len
        yield return RollCredits();

        ShowButtons();
    }

    private string BuildSummary()
    {
        var tier = VillageTrustManager.Instance.TierOf(data.trust);
        string tierColor = "#" + ColorUtility.ToHtmlStringRGB(def.accent);
        string text = "<size=26><color=" + tierColor + ">" + def.label.ToUpperInvariant() + " · " + def.title + "</color></size>\n\n" +
                      "Niềm tin của làng:  <b>" + data.trust + "</b>/" + VillageTrustManager.MaxValue +
                      "  <color=" + tierColor + ">(" + VillageTrustManager.TierLabel(tier) + ")</color>";
        if (data.questsTotal > 0)
        {
            text += "\nViệc đã giúp làng:  <b>" + data.questsCompleted + "</b>/" + data.questsTotal;
            if (data.questsFailed > 0)
                text += "   ·   Bỏ dở: " + data.questsFailed;
        }

        // Goi y cho lan choi sau
        if (data.ending != EndingType.A)
            text += "\n\n<size=22><color=#FFFFFFAA>Giúp đỡ thêm nhiều người trong làng để đón một cái Tết trọn vẹn hơn.</color></size>";
        return text;
    }

    private IEnumerator RollCredits()
    {
        creditsGroup.alpha = 1f;
        LayoutRebuilder.ForceRebuildLayoutImmediate(creditsRoll);
        float height = creditsRoll.rect.height;
        float startY = -540f - 40f;
        float endY = 540f + height + 40f;
        float t = 0f;

        while (t < CreditsSeconds)
        {
            if (skipAll || ConsumeAdvance())
                break;
            t += Time.unscaledDeltaTime;
            creditsRoll.anchoredPosition = new Vector2(0f, Mathf.Lerp(startY, endY, t / CreditsSeconds));
            yield return null;
        }

        creditsGroup.alpha = 0f;
    }

    private void ShowButtons()
    {
        acceptInput = false;
        skipAll = true; // tat cac hieu ung cho
        hintText.text = "";
        captionGroup.alpha = lineGroup.alpha = messageGroup.alpha = summaryGroup.alpha = 0f;

        // Ket lai tieu de o tren nut
        titleGroup.alpha = 1f;
        ((RectTransform)titleGroup.transform).anchoredPosition = new Vector2(0f, 150f);

        buttonsGroup.alpha = 1f;
        buttonsGroup.interactable = buttonsGroup.blocksRaycasts = true;
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].PlayEntrance(0.1f + i * 0.12f);
        if (buttons.Count > 0 && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);

        OnSequenceFinished?.Invoke(data.ending);
    }

    private void BackToTitle()
    {
        buttonsGroup.interactable = false;
        if (overlayMode)
            Time.timeScale = previousTimeScale;
        if (!LoadingScreen.Load(PauseMenuUI.TitleSceneName))
            SceneManager.LoadScene(PauseMenuUI.TitleSceneName);
    }

    private static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ cho / chuyen canh

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (acceptInput)
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                skipAll = true;
            else if ((keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame ||
                                           keyboard.numpadEnterKey.wasPressedThisFrame)) ||
                     (mouse != null && mouse.leftButton.wasPressedThisFrame))
                advance = true;
        }

        // Hoa mai xoay cham, "tho" nhe
        if (mai != null)
        {
            mai.Rotate(0f, 0f, -6f * dt);
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 0.8f) * 0.03f * def.maiBloom;
            float s = Mathf.Lerp(0.75f, 1f, def.maiBloom) * pulse;
            mai.localScale = new Vector3(s, s, 1f);
        }

        if (fireworksOn && !skipAll)
        {
            fireworkTimer -= dt;
            if (fireworkTimer <= 0f)
            {
                fireworkTimer = UnityEngine.Random.Range(0.35f, 0.8f);
                StartCoroutine(Firework());
            }
        }
    }

    private bool ConsumeAdvance()
    {
        if (!advance)
            return false;
        advance = false;
        return true;
    }

    private IEnumerator Hold(float seconds)
    {
        advance = false;
        float t = 0f;
        while (t < seconds && !skipAll)
        {
            if (ConsumeAdvance())
                yield break;
            t += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator FadeGroup(CanvasGroup group, float to, float seconds)
    {
        float from = group.alpha;
        float t = 0f;
        while (t < seconds && !skipAll)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }

        group.alpha = to;
    }

    private IEnumerator Fade(Image image, float from, float to, float seconds, bool ignoreSkip)
    {
        float t = 0f;
        while (t < seconds && (ignoreSkip || !skipAll))
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(image, Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }

        SetAlpha(image, to);
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        var c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private IEnumerator Firework()
    {
        const int sparks = 22;
        var center = new Vector2(UnityEngine.Random.Range(-760f, 760f), UnityEngine.Random.Range(120f, 420f));
        Color color = Color.HSVToRGB(UnityEngine.Random.Range(0f, 1f) < 0.5f ? UnityEngine.Random.Range(0.0f, 0.14f)
            : UnityEngine.Random.Range(0.5f, 0.95f), 0.55f, 1f);
        float radius = UnityEngine.Random.Range(110f, 190f);

        var dots = new Image[sparks];
        var dirs = new Vector2[sparks];
        for (int i = 0; i < sparks; i++)
        {
            dots[i] = CreateImage("Spark", fireworksLayer, TetUIIcons.Dot, color);
            var rect = dots[i].rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(9f, 9f);
            rect.anchoredPosition = center;
            float angle = (i + UnityEngine.Random.Range(-0.3f, 0.3f)) / sparks * Mathf.PI * 2f;
            dirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * UnityEngine.Random.Range(0.75f, 1.05f);
        }

        const float duration = 1.6f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = t / duration;
            float spread = 1f - (1f - k) * (1f - k) * (1f - k);
            for (int i = 0; i < sparks; i++)
            {
                if (dots[i] == null) continue;
                dots[i].rectTransform.anchoredPosition = center + dirs[i] * (radius * spread) + Vector2.down * (60f * k * k);
                SetAlpha(dots[i], 1f - k * k);
                float size = Mathf.Lerp(10f, 4f, k);
                dots[i].rectTransform.sizeDelta = new Vector2(size, size);
            }
            yield return null;
        }

        foreach (var dot in dots)
            if (dot != null) Destroy(dot.gameObject);
    }

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("Ending_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90; // tren moi HUD / tui do, duoi man hinh tai

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root = (RectTransform)canvasGO.transform;

        // Bau troi: co canh 3D thi chi phu mo phia duoi de doc chu
        sky = CreateImage("Sky", root, CreateGradientSprite(def.skyTop, def.skyBottom), Color.white);
        Stretch(sky.rectTransform);
        if (hasStage)
        {
            sky.sprite = CreateGradientSprite(new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.75f));
        }

        fireworksLayer = CreateRect("Fireworks", root);
        Stretch(fireworksLayer);

        // Hoa mai giua man hinh (A no ro, C ua tan)
        if (!hasStage)
        {
            maiGlow = CreateImage("MaiGlow", root, TetUISprites.Glow, new Color(def.accent.r, def.accent.g, def.accent.b, 0.35f * def.maiBloom));
            Place(maiGlow.rectTransform, new Vector2(0f, 150f), new Vector2(620f, 620f));
            maiImage = CreateImage("Mai", root, TetUISprites.MaiFlower,
                Color.Lerp(new Color(0.45f, 0.42f, 0.38f, 0.55f), Color.white, def.maiBloom));
            maiImage.preserveAspect = true;
            mai = maiImage.rectTransform;
            Place(mai, new Vector2(0f, 150f), new Vector2(300f, 300f));
        }

        // Tieu de
        titleGroup = CreateGroup("Title", root, new Vector2(0f, 40f), new Vector2(1600f, 220f));
        labelText = CreateText("Label", titleGroup.transform, 28, def.accent, TextAnchor.MiddleCenter);
        labelText.text = def.label.ToUpperInvariant();
        PlaceInGroup(labelText.rectTransform, 60f, 40f);
        titleText = CreateText("TitleText", titleGroup.transform, 76, Color.white, TextAnchor.MiddleCenter);
        titleText.fontStyle = FontStyle.Bold;
        titleText.text = def.title;
        PlaceInGroup(titleText.rectTransform, -20f, 100f);

        // Loi ke tung canh
        captionGroup = CreateGroup("Caption", root, new Vector2(0f, -250f), new Vector2(1500f, 120f));
        captionText = CreateText("CaptionText", captionGroup.transform, 40, Color.white, TextAnchor.MiddleCenter);
        captionText.horizontalOverflow = HorizontalWrapMode.Wrap;
        Stretch(captionText.rectTransform);

        // Hoi thoai
        lineGroup = CreateGroup("Line", root, new Vector2(0f, -260f), new Vector2(1300f, 170f));
        var panel = CreateImage("Panel", lineGroup.transform, TetUIIcons.RoundRect, new Color(0.05f, 0.03f, 0.02f, 0.6f));
        panel.type = Image.Type.Sliced;
        Stretch(panel.rectTransform);
        speakerText = CreateText("Speaker", lineGroup.transform, 28, def.accent, TextAnchor.MiddleLeft);
        speakerText.fontStyle = FontStyle.Bold;
        PlaceRow(speakerText.rectTransform, -18f, 36f);
        lineText = CreateText("LineText", lineGroup.transform, 38, Color.white, TextAnchor.MiddleLeft);
        lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        PlaceRow(lineText.rectTransform, -62f, 90f);

        // Loi ket
        messageGroup = CreateGroup("Message", root, new Vector2(0f, -120f), new Vector2(1500f, 360f));
        messageText = CreateText("MessageText", messageGroup.transform, 44, Color.white, TextAnchor.MiddleCenter);
        messageText.fontStyle = FontStyle.Italic;
        messageText.lineSpacing = 1.15f;
        messageText.text = def.message;
        Stretch(messageText.rectTransform);

        // Tong ket
        summaryGroup = CreateGroup("Summary", root, new Vector2(0f, -150f), new Vector2(1400f, 320f));
        var summaryPanel = CreateImage("Panel", summaryGroup.transform, TetUIIcons.RoundRect, new Color(0.05f, 0.03f, 0.02f, 0.55f));
        summaryPanel.type = Image.Type.Sliced;
        Stretch(summaryPanel.rectTransform);
        summaryText = CreateText("SummaryText", summaryGroup.transform, 30, Color.white, TextAnchor.MiddleCenter);
        summaryText.horizontalOverflow = HorizontalWrapMode.Wrap;
        summaryText.lineSpacing = 1.1f;
        Stretch(summaryText.rectTransform);
        summaryText.rectTransform.offsetMin = new Vector2(40f, 20f);
        summaryText.rectTransform.offsetMax = new Vector2(-40f, -20f);

        BuildCredits();
        BuildButtons();

        hintText = CreateText("Hint", root, 20, new Color(1f, 1f, 1f, 0.55f), TextAnchor.LowerRight);
        var hintRect = hintText.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-36f, 28f);
        hintRect.sizeDelta = new Vector2(700f, 30f);
        hintText.text = "Space / Click: tiếp   ·   Esc: bỏ qua";

        blackout = CreateImage("Blackout", root, null, Color.black);
        Stretch(blackout.rectTransform);
    }

    private void BuildCredits()
    {
        creditsGroup = CreateGroup("Credits", root, Vector2.zero, Vector2.zero);
        Stretch((RectTransform)creditsGroup.transform);

        creditsRoll = CreateRect("Roll", creditsGroup.transform);
        creditsRoll.anchorMin = creditsRoll.anchorMax = new Vector2(0.5f, 0.5f);
        creditsRoll.pivot = new Vector2(0.5f, 1f);
        creditsRoll.sizeDelta = new Vector2(1200f, 0f);
        var layout = creditsRoll.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 14f;
        creditsRoll.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        AddCreditLine(EndingContent.GameTitle, 54, def.accent, true);
        AddCreditGap(50f);
        AddCreditLine("NHÓM THỰC HIỆN", 26, def.accent, true);
        foreach (var name in EndingContent.TeamMembers)
            AddCreditLine(name, 36, Color.white, false);

        if (EndingContent.Lecturers.Length > 0)
        {
            AddCreditGap(40f);
            AddCreditLine("GIẢNG VIÊN HƯỚNG DẪN", 26, def.accent, true);
            foreach (var name in EndingContent.Lecturers)
                AddCreditLine(name, 36, Color.white, false);
        }

        AddCreditGap(60f);
        AddCreditLine("Cảm ơn bạn đã về quê ăn Tết cùng chúng mình.", 30, new Color(1f, 1f, 1f, 0.85f), false);
        AddCreditGap(30f);
        AddCreditLine("HẾT", 40, def.accent, true);

        creditsGroup.alpha = 0f;
    }

    private void AddCreditLine(string text, int size, Color color, bool bold)
    {
        var line = CreateText("Credit", creditsRoll, size, color, TextAnchor.MiddleCenter);
        line.text = text;
        line.horizontalOverflow = HorizontalWrapMode.Wrap;
        if (bold) line.fontStyle = FontStyle.Bold;
        line.gameObject.AddComponent<LayoutElement>().preferredHeight = size * 1.5f;
    }

    private void AddCreditGap(float height)
    {
        var gap = CreateRect("Gap", creditsRoll);
        gap.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
    }

    private void BuildButtons()
    {
        buttonsGroup = CreateGroup("Buttons", root, new Vector2(0f, -150f), new Vector2(520f, 220f));
        buttonsGroup.interactable = buttonsGroup.blocksRaycasts = false;
        buttonsHolder = (RectTransform)buttonsGroup.transform;
        var layout = buttonsHolder.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 16f;

        buttons.Add(TitleMenuButton.Create(buttonsHolder, "Về màn hình chính", font, 32, 84f, BackToTitle));
        buttons.Add(TitleMenuButton.Create(buttonsHolder, "Thoát game", font, 32, 84f, QuitGame));
    }

    // ------------------------------------------------------------------ helper

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private static Sprite CreateGradientSprite(Color top, Color bottom)
    {
        const int height = 64;
        var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        for (int y = 0; y < height; y++)
            texture.SetPixel(0, y, Color.Lerp(bottom, top, y / (height - 1f)));
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, 1f, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private CanvasGroup CreateGroup(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = CreateRect(name, parent);
        Place(rect, position, size);
        var group = rect.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void PlaceInGroup(RectTransform rect, float y, float height)
    {
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(0f, height);
    }

    private static void PlaceRow(RectTransform rect, float top, float height)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(48f, top - height);
        rect.offsetMax = new Vector2(-48f, top);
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
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }
}
