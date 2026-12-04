using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Bang Cai dat phong cach Tet: 3 tab Am thanh / Do hoa / Dieu khien,
/// nut Mac dinh (co hoi lai) / Huy / Ap dung. Tu dung UI bang code.
/// Mo bang SettingsUI.Open(font, onClosed). [Esc] = Huy.
/// </summary>
public class SettingsUI : MonoBehaviour
{
    private static SettingsUI instance;

    public static bool IsOpen => instance != null && instance.open;

    // ------------------------------------------------------------------ mau

    private static readonly Color Gold = new Color(1f, 0.84f, 0.42f, 1f);
    private static readonly Color GoldDeep = new Color(0.93f, 0.68f, 0.24f, 1f);
    private static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
    private static readonly Color DarkRed = new Color(0.30f, 0.04f, 0.03f, 1f);
    private static readonly Color ContentRed = new Color(0.36f, 0.05f, 0.04f, 0.72f);
    private static readonly Color FieldRed = new Color(0.45f, 0.06f, 0.05f, 1f);
    private static readonly Color ButtonRed = new Color(0.62f, 0.10f, 0.07f, 1f);
    private static readonly Color ApplyRed = new Color(0.86f, 0.16f, 0.10f, 1f);
    private static readonly Color TrackColor = new Color(0.18f, 0.03f, 0.02f, 0.9f);
    private static readonly Color ToggleOn = new Color(0.42f, 0.74f, 0.22f, 1f);
    private static readonly Color ToggleOff = new Color(0.42f, 0.36f, 0.35f, 1f);
    private static readonly Color PeachPink = new Color(1f, 0.74f, 0.80f, 1f);

    private const float PanelWidth = 1120f;
    private const float PanelHeight = 780f;
    private const float ContentTop = -200f;
    private const float ContentBottom = 122f;

    // ------------------------------------------------------------------ trang thai

    private Font font;
    private bool open;
    private Action onClosed;
    private SettingsData pending;

    private CanvasGroup rootGroup;
    private RectTransform panel;
    private RectTransform popupLayer;
    private CanvasGroup confirmGroup;
    private Button confirmCancelButton;

    private readonly List<(Image fill, Image outline, Text label, Image icon, GameObject page)> tabs =
        new List<(Image, Image, Text, Image, GameObject)>();
    private int currentTab;

    // Cac o can cap nhat khi doi gia tri (nut Mac dinh)
    private readonly List<Action> refreshers = new List<Action>();

    private GameObject openPopup;

    // ------------------------------------------------------------------ mo / dong

    /// <summary>Mo bang Cai dat. onClosed duoc goi khi dong (Huy hoac Ap dung).</summary>
    public static void Open(Font font, Action onClosed = null)
    {
        if (instance == null)
        {
            var go = new GameObject("SettingsUI");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SettingsUI>();
            instance.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            instance.Build();
        }

        instance.Show(onClosed);
    }

    private void Show(Action closedCallback)
    {
        if (open)
            return;

        open = true;
        onClosed = closedCallback;
        pending = GameSettings.Current.Clone();
        UIState.OpenMenu();
        EnsureEventSystem();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        RefreshAll();
        SelectTab(0);
        SetConfirmVisible(false);
        SetGroupVisible(rootGroup, true);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void Close(bool apply)
    {
        if (!open)
            return;

        ClosePopup();

        if (apply)
            GameSettings.Apply(pending);
        else
            GameSettings.PreviewAudio(null);

        open = false;
        SetGroupVisible(rootGroup, false);
        UIState.CloseMenu();
        EventSystem.current?.SetSelectedGameObject(null);

        var callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            if (open)
                UIState.CloseMenu();
            instance = null;
        }
    }

    private void Update()
    {
        if (!open)
            return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            return;

        if (openPopup != null)
            ClosePopup();
        else if (confirmGroup.alpha > 0f)
            SetConfirmVisible(false);
        else
            Close(false);
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        esGO.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private void RefreshAll()
    {
        foreach (var refresh in refreshers)
            refresh();
    }

    private void PreviewAudio()
    {
        GameSettings.PreviewAudio(pending);
    }

    // ------------------------------------------------------------------ dung khung

    private void Build()
    {
        var canvasGO = new GameObject("SettingsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120; // tren menu chinh (100) va tui do (60)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = NewRect("Root", canvasGO.transform);
        Stretch(root);
        rootGroup = root.gameObject.AddComponent<CanvasGroup>();

        var dim = NewImage("Dim", root, null, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;

        // Bang chinh: son mai do vien vang
        var plaque = NewImage("Panel", root, TetUISprites.Plaque, Color.white);
        plaque.type = Image.Type.Sliced;
        plaque.raycastTarget = true;
        panel = plaque.rectTransform;
        Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelWidth, PanelHeight));

        BuildHeader();
        BuildTabs();
        BuildContentFrame();
        BuildAudioPage(AddPage("AudioPage"));
        BuildGraphicsPage(AddPage("GraphicsPage"));
        BuildControlsPage(AddPage("ControlsPage"));
        BuildFooter();
        BuildDecorations();

        popupLayer = NewRect("PopupLayer", panel);
        Stretch(popupLayer);

        BuildConfirm(root);
        SetGroupVisible(rootGroup, false);
    }

    private void BuildHeader()
    {
        var title = NewText("Title", panel, 50, Gold, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        title.text = "CÀI ĐẶT";
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(28f, -64f), new Vector2(360f, 70f));

        var gear = NewImage("Gear", panel, TetUIIcons.Gear, Gold);
        Place(gear.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(28f - title.preferredWidth * 0.5f - 34f, -64f), new Vector2(50f, 50f));

        // Hoa van hai ben tieu de
        for (int side = -1; side <= 1; side += 2)
        {
            var line = NewImage("TitleLine", panel, null, new Color(Gold.r, Gold.g, Gold.b, 0.55f));
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(side * 250f, -64f), new Vector2(120f, 3f));
            var dot = NewImage("TitleDot", panel, TetUISprites.MaiFlower, Color.white);
            Place(dot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(side * 322f, -64f), new Vector2(26f, 26f));
        }

        // Nut dong (X) goc tren phai
        var close = NewImage("CloseButton", panel, TetUIIcons.Dot, DarkRed);
        close.raycastTarget = true;
        Place(close.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-56f, -56f), new Vector2(58f, 58f));
        var ring = NewImage("Ring", close.rectTransform, TetUISprites.Ring, Gold);
        Stretch(ring.rectTransform);
        var x = NewImage("X", close.rectTransform, TetUIIcons.Close, Gold);
        Place(x.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
        AddButton(close, () => Close(false));
    }

    private void BuildTabs()
    {
        string[] labels = { "Âm thanh", "Đồ họa", "Điều khiển" };
        Sprite[] icons = { TetUIIcons.Speaker, TetUIIcons.Monitor, TetUIIcons.Mouse };
        const float width = 300f;
        const float gap = 34f;

        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            float x = (i - 1) * (width + gap);

            var fill = NewImage("Tab_" + labels[i], panel, TetUIIcons.RoundRect, FieldRed);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = true;
            Place(fill.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(x, -146f), new Vector2(width, 62f));

            var outline = NewImage("Outline", fill.rectTransform, TetUIIcons.RoundRectOutline, Gold);
            outline.type = Image.Type.Sliced;
            Stretch(outline.rectTransform);

            var (icon, label) = AddIconLabel(fill.rectTransform, icons[i], labels[i], 28, Cream, 30f);
            AddButton(fill, () => SelectTab(index));
            tabs.Add((fill, outline, label, icon, null));
        }
    }

    private void BuildContentFrame()
    {
        var content = NewImage("ContentFrame", panel, TetUIIcons.RoundRect, ContentRed);
        content.type = Image.Type.Sliced;
        content.rectTransform.anchorMin = new Vector2(0f, 0f);
        content.rectTransform.anchorMax = new Vector2(1f, 1f);
        content.rectTransform.offsetMin = new Vector2(52f, ContentBottom);
        content.rectTransform.offsetMax = new Vector2(-52f, ContentTop + 14f);

        var outline = NewImage("Outline", content.rectTransform, TetUIIcons.RoundRectOutline,
            new Color(Gold.r, Gold.g, Gold.b, 0.45f));
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);
    }

    private RectTransform AddPage(string name)
    {
        var page = NewRect(name, panel);
        page.anchorMin = new Vector2(0f, 0f);
        page.anchorMax = new Vector2(1f, 1f);
        page.offsetMin = new Vector2(52f, ContentBottom);
        page.offsetMax = new Vector2(-52f, ContentTop);

        int index = tabs.FindIndex(t => t.page == null);
        var tab = tabs[index];
        tabs[index] = (tab.fill, tab.outline, tab.label, tab.icon, page.gameObject);
        return page;
    }

    private void SelectTab(int index)
    {
        ClosePopup();
        currentTab = index;

        for (int i = 0; i < tabs.Count; i++)
        {
            bool active = i == index;
            var tab = tabs[i];
            tab.fill.color = active ? Gold : FieldRed;
            tab.outline.color = active ? Cream : Gold;
            tab.label.color = active ? DarkRed : Cream;
            tab.label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            tab.icon.color = active ? DarkRed : Cream;
            tab.page.SetActive(active);
        }
    }

    private void BuildFooter()
    {
        AddFooterButton("Mặc định", TetUIIcons.Reset, ButtonRed, -330f, () => SetConfirmVisible(true));
        AddFooterButton("Hủy", null, ButtonRed, 0f, () => Close(false));
        AddFooterButton("Áp dụng", TetUIIcons.Check, ApplyRed, 330f, () => Close(true));
    }

    private void AddFooterButton(string text, Sprite icon, Color color, float x, UnityAction onClick)
    {
        var button = CreateFancyButton(panel, text, icon, color, new Vector2(270f, 70f), onClick);
        Place(button, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(x, 60f), new Vector2(270f, 70f));
    }

    private void BuildDecorations()
    {
        // Canh dao hong goc tren trai, mai vang goc duoi trai (nhu anh mau)
        AddFlower(new Vector2(18f, -18f), 64f, PeachPink, 10f);
        AddFlower(new Vector2(70f, -8f), 44f, PeachPink, -20f);
        AddFlower(new Vector2(8f, -76f), 40f, PeachPink, 35f);
        AddFlower(new Vector2(118f, -22f), 30f, PeachPink, 5f);

        AddFlower(new Vector2(14f, -(PanelHeight - 24f)), 60f, Color.white, 15f);
        AddFlower(new Vector2(62f, -(PanelHeight - 10f)), 40f, Color.white, -10f);
        AddFlower(new Vector2(4f, -(PanelHeight - 86f)), 34f, Color.white, 40f);
    }

    private void AddFlower(Vector2 topLeftOffset, float size, Color color, float angle)
    {
        var flower = NewImage("Flower", panel, TetUISprites.MaiFlower, color);
        Place(flower.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), topLeftOffset, new Vector2(size, size));
        flower.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // ------------------------------------------------------------------ tab Am thanh

    private void BuildAudioPage(RectTransform page)
    {
        AddVolumeRow(page, 0, TetUIIcons.Speaker, "Âm lượng tổng", () => pending.masterVolume, v => pending.masterVolume = v);
        AddVolumeRow(page, 1, TetUIIcons.MusicNote, "Nhạc nền", () => pending.musicVolume, v => pending.musicVolume = v);
        AddVolumeRow(page, 2, TetUIIcons.Sparkle, "Hiệu ứng âm thanh", () => pending.sfxVolume, v => pending.sfxVolume = v);
        AddVolumeRow(page, 3, TetUIIcons.Microphone, "Giọng nói", () => pending.voiceVolume, v => pending.voiceVolume = v);
    }

    private void AddVolumeRow(RectTransform page, int row, Sprite icon, string label,
        Func<float> getter, Action<float> setter)
    {
        float y = -70f - row * 98f;
        AddRowLabel(page, icon, label, y);

        var value = NewText("Value", page, 28, Cream, TextAnchor.MiddleRight);
        Place(value.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-34f, y), new Vector2(100f, 40f));

        var slider = CreateSlider(page, new Vector2(440f, y), 430f, 0f, 1f);
        slider.onValueChanged.AddListener(v =>
        {
            setter(v);
            value.text = Mathf.RoundToInt(v * 100f) + "%";
            PreviewAudio();
        });

        refreshers.Add(() =>
        {
            slider.SetValueWithoutNotify(getter());
            value.text = Mathf.RoundToInt(getter() * 100f) + "%";
        });
    }

    // ------------------------------------------------------------------ tab Do hoa

    private void BuildGraphicsPage(RectTransform page)
    {
        // Do phan giai
        var resolutions = GameSettings.AvailableResolutions();
        AddDropdownRow(page, -52f, TetUIIcons.Monitor, "Độ phân giải",
            () =>
            {
                var labels = new List<string>();
                foreach (var r in resolutions)
                    labels.Add(GameSettings.ResolutionLabel(r));
                return labels;
            },
            () =>
            {
                var size = new Vector2Int(pending.resolutionWidth, pending.resolutionHeight);
                if (size.x <= 0)
                    size = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
                int index = resolutions.IndexOf(size);
                return index >= 0 ? index : 0;
            },
            i =>
            {
                pending.resolutionWidth = resolutions[i].x;
                pending.resolutionHeight = resolutions[i].y;
            });

        // Che do hien thi
        AddDropdownRow(page, -118f, TetUIIcons.Expand, "Chế độ hiển thị",
            () =>
            {
                var labels = new List<string>();
                foreach (var mode in GameSettings.DisplayModes)
                    labels.Add(GameSettings.DisplayModeLabel(mode));
                return labels;
            },
            () => Mathf.Max(0, Array.IndexOf(GameSettings.DisplayModes, pending.displayMode)),
            i => pending.displayMode = GameSettings.DisplayModes[i]);

        // Chat luong do hoa
        AddDropdownRow(page, -184f, TetUIIcons.Layers, "Chất lượng đồ họa",
            () =>
            {
                var labels = new List<string>();
                for (int i = 0; i < QualitySettings.names.Length; i++)
                    labels.Add(GameSettings.QualityLabel(i));
                return labels;
            },
            () => pending.qualityLevel >= 0 ? pending.qualityLevel : QualitySettings.GetQualityLevel(),
            i => pending.qualityLevel = i);

        var separator = NewImage("Separator", page, null, new Color(Gold.r, Gold.g, Gold.b, 0.35f));
        separator.rectTransform.anchorMin = new Vector2(0f, 1f);
        separator.rectTransform.anchorMax = new Vector2(1f, 1f);
        separator.rectTransform.offsetMin = new Vector2(30f, -230f);
        separator.rectTransform.offsetMax = new Vector2(-30f, -228f);

        AddToggleRow(page, -276f, TetUIIcons.Sun, "Bóng đổ", () => pending.shadows, v => pending.shadows = v);
        AddToggleRow(page, -340f, TetUIIcons.Hash, "Khử răng cưa (Anti-Aliasing)",
            () => pending.antiAliasing, v => pending.antiAliasing = v);
        AddToggleRow(page, -404f, TetUIIcons.Sparkle, "Hiệu ứng hậu kỳ (Post-Processing)",
            () => pending.postProcessing, v => pending.postProcessing = v);
    }

    // ------------------------------------------------------------------ tab Dieu khien

    private void BuildControlsPage(RectTransform page)
    {
        // Do nhay chuot
        const float sensY = -52f;
        AddRowLabel(page, TetUIIcons.Mouse, "Độ nhạy chuột", sensY);

        var value = NewText("Value", page, 26, Cream, TextAnchor.MiddleCenter);
        var valueBox = NewImage("ValueBox", page, TetUIIcons.RoundRect, FieldRed);
        valueBox.type = Image.Type.Sliced;
        Place(valueBox.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-30f, sensY), new Vector2(96f, 44f));
        value.transform.SetParent(valueBox.transform, false);
        Stretch(value.rectTransform);
        var valueOutline = NewImage("Outline", valueBox.rectTransform, TetUIIcons.RoundRectOutline, Gold);
        valueOutline.type = Image.Type.Sliced;
        Stretch(valueOutline.rectTransform);

        var slider = CreateSlider(page, new Vector2(440f, sensY), 400f, SettingsData.MinSensitivity, SettingsData.MaxSensitivity);
        slider.onValueChanged.AddListener(v =>
        {
            pending.mouseSensitivity = Mathf.Round(v * 20f) / 20f;
            value.text = pending.mouseSensitivity.ToString("0.00");
        });
        refreshers.Add(() =>
        {
            slider.SetValueWithoutNotify(pending.mouseSensitivity);
            value.text = pending.mouseSensitivity.ToString("0.00");
        });

        AddToggleRow(page, -118f, TetUIIcons.UpDown, "Đảo chiều trục Y (chuột)", () => pending.invertY, v => pending.invertY = v);

        // Bang phim
        var header = NewImage("KeysHeader", page, TetUIIcons.RoundRect, FieldRed);
        header.type = Image.Type.Sliced;
        Place(header.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -182f), new Vector2(320f, 48f));
        var headerOutline = NewImage("Outline", header.rectTransform, TetUIIcons.RoundRectOutline, Gold);
        headerOutline.type = Image.Type.Sliced;
        Stretch(headerOutline.rectTransform);
        var headerText = NewText("Text", header.rectTransform, 26, Gold, TextAnchor.MiddleCenter);
        headerText.fontStyle = FontStyle.Bold;
        headerText.text = "Phím điều khiển";
        Stretch(headerText.rectTransform);

        string[,] left =
        {
            { "Di chuyển tiến", "W" }, { "Di chuyển lùi", "S" }, { "Di chuyển trái", "A" },
            { "Di chuyển phải", "D" }, { "Nhảy", "Space" }
        };
        string[,] right =
        {
            { "Nói chuyện / Chuyển map", "E" }, { "Nhặt đồ / Mở cửa", "F" }, { "Mở túi đồ", "I" },
            { "Danh sách nhiệm vụ", "M" }, { "Đổi góc nhìn", "V" }
        };

        for (int i = 0; i < left.GetLength(0); i++)
        {
            float y = -236f - i * 46f;
            AddKeyRow(page, 30f, 300f, y, left[i, 0], left[i, 1]);
            AddKeyRow(page, 520f, 340f, y, right[i, 0], right[i, 1]);
        }
    }

    private void AddKeyRow(RectTransform page, float x, float labelWidth, float y, string action, string key)
    {
        var label = NewText("Key_" + key, page, 25, Cream, TextAnchor.MiddleLeft);
        Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(labelWidth, 40f));
        label.text = action;

        var box = NewImage("KeyBox", page, TetUIIcons.RoundRect, new Color(0.22f, 0.03f, 0.02f, 0.95f));
        box.type = Image.Type.Sliced;
        Place(box.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x + labelWidth + 10f, y), new Vector2(96f, 38f));
        var outline = NewImage("Outline", box.rectTransform, TetUIIcons.RoundRectOutline, new Color(1f, 1f, 1f, 0.85f));
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);
        var text = NewText("Text", box.rectTransform, key.Length > 2 ? 20 : 24, Color.white, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        text.text = key;
        Stretch(text.rectTransform);
    }

    // ------------------------------------------------------------------ hang dung chung

    private void AddRowLabel(RectTransform page, Sprite icon, string label, float y)
    {
        var image = NewImage("Icon", page, icon, Gold);
        Place(image.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(56f, y), new Vector2(38f, 38f));

        var text = NewText("Label", page, 29, Cream, TextAnchor.MiddleLeft);
        Place(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(96f, y), new Vector2(380f, 44f));
        text.text = label;
    }

    private Slider CreateSlider(RectTransform page, Vector2 leftCenter, float width, float min, float max)
    {
        var root = NewRect("Slider", page);
        Place(root, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(leftCenter.x, leftCenter.y), new Vector2(width, 44f));

        var track = NewImage("Track", root, TetUIIcons.RoundRect, TrackColor);
        track.type = Image.Type.Sliced;
        track.pixelsPerUnitMultiplier = 2.4f;
        track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0f, 16f);
        track.raycastTarget = true;

        var fillArea = NewRect("FillArea", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.sizeDelta = new Vector2(0f, 16f);

        var fill = NewImage("Fill", fillArea, TetUIIcons.RoundRect, GoldDeep);
        fill.type = Image.Type.Sliced;
        fill.pixelsPerUnitMultiplier = 2.4f;
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        var handleArea = NewRect("HandleArea", root);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(14f, 0f);
        handleArea.offsetMax = new Vector2(-14f, 0f);

        var handle = NewImage("Handle", handleArea, TetUISprites.MaiFlower, Color.white);
        handle.rectTransform.sizeDelta = new Vector2(46f, 46f);
        handle.raycastTarget = true;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.transition = Selectable.Transition.ColorTint;
        var colors = slider.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.95f, 0.8f);
        colors.pressedColor = new Color(0.9f, 0.8f, 0.6f);
        slider.colors = colors;
        return slider;
    }

    private void AddToggleRow(RectTransform page, float y, Sprite icon, string label, Func<bool> getter, Action<bool> setter)
    {
        AddRowLabel(page, icon, label, y);

        var background = NewImage("Toggle", page, TetUIIcons.Pill, ToggleOff);
        background.raycastTarget = true;
        Place(background.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-34f, y), new Vector2(76f, 38f));

        var knob = NewImage("Knob", background.rectTransform, TetUIIcons.Dot, Color.white);
        knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        knob.rectTransform.sizeDelta = new Vector2(30f, 30f);

        void Show(bool on)
        {
            background.color = on ? ToggleOn : ToggleOff;
            knob.rectTransform.anchoredPosition = new Vector2(on ? 19f : -19f, 0f);
        }

        AddButton(background, () =>
        {
            bool next = !getter();
            setter(next);
            Show(next);
        });

        refreshers.Add(() => Show(getter()));
    }

    private void AddDropdownRow(RectTransform page, float y, Sprite icon, string label,
        Func<List<string>> options, Func<int> getIndex, Action<int> setIndex)
    {
        AddRowLabel(page, icon, label, y);

        var box = NewImage("Dropdown", page, TetUIIcons.RoundRect, FieldRed);
        box.type = Image.Type.Sliced;
        box.raycastTarget = true;
        Place(box.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-30f, y), new Vector2(420f, 52f));

        var outline = NewImage("Outline", box.rectTransform, TetUIIcons.RoundRectOutline, Gold);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        var text = NewText("Value", box.rectTransform, 25, Cream, TextAnchor.MiddleLeft);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(20f, 0f);
        text.rectTransform.offsetMax = new Vector2(-54f, 0f);

        var caret = NewImage("Caret", box.rectTransform, TetUIIcons.CaretDown, Gold);
        Place(caret.rectTransform, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-28f, 0f), new Vector2(22f, 22f));

        void Show()
        {
            var list = options();
            int index = Mathf.Clamp(getIndex(), 0, Mathf.Max(0, list.Count - 1));
            text.text = list.Count > 0 ? list[index] : "-";
        }

        AddButton(box, () => OpenPopup(box.rectTransform, options(), getIndex(), i =>
        {
            setIndex(i);
            Show();
        }));

        refreshers.Add(Show);
    }

    // ------------------------------------------------------------------ danh sach xo xuong

    private void OpenPopup(RectTransform anchor, List<string> options, int selected, Action<int> onPick)
    {
        ClosePopup();
        if (options.Count == 0)
            return;

        // Lop chan: bam ra ngoai de dong
        var blocker = NewImage("PopupBlocker", popupLayer, null, new Color(0f, 0f, 0f, 0f));
        blocker.raycastTarget = true;
        blocker.rectTransform.anchorMin = blocker.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        blocker.rectTransform.sizeDelta = new Vector2(4000f, 4000f);
        AddButton(blocker, ClosePopup);
        openPopup = blocker.gameObject;

        const float rowHeight = 46f;
        float width = anchor.rect.width;
        var list = NewImage("Popup", blocker.rectTransform, TetUIIcons.RoundRect, DarkRed);
        list.type = Image.Type.Sliced;
        list.raycastTarget = true;
        var listRect = list.rectTransform;
        listRect.anchorMin = listRect.anchorMax = new Vector2(0.5f, 0.5f);
        listRect.pivot = new Vector2(1f, 1f);
        listRect.sizeDelta = new Vector2(width, options.Count * rowHeight + 12f);

        // Dat ngay duoi o dang chon (anchor co pivot ben phai, giua)
        Vector3 bottomRight = anchor.TransformPoint(new Vector3(anchor.rect.xMax, anchor.rect.yMin - 4f, 0f));
        listRect.position = bottomRight;

        var outline = NewImage("Outline", listRect, TetUIIcons.RoundRectOutline, Gold);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        for (int i = 0; i < options.Count; i++)
        {
            int index = i;
            // Nen vang; do dam do mau cua Button quyet dinh (an / re chuot / dang chon)
            var row = NewImage("Option_" + i, listRect, TetUIIcons.RoundRect, Gold);
            row.type = Image.Type.Sliced;
            row.raycastTarget = true;
            row.rectTransform.anchorMin = new Vector2(0f, 1f);
            row.rectTransform.anchorMax = new Vector2(1f, 1f);
            row.rectTransform.pivot = new Vector2(0.5f, 1f);
            row.rectTransform.offsetMin = new Vector2(6f, -6f - (i + 1) * rowHeight);
            row.rectTransform.offsetMax = new Vector2(-6f, -6f - i * rowHeight);

            var label = NewText("Text", row.rectTransform, 24, i == selected ? DarkRed : Cream, TextAnchor.MiddleLeft);
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(16f, 0f);
            label.text = options[i];

            var button = AddButton(row, () =>
            {
                onPick(index);
                ClosePopup();
            });
            var colors = button.colors;
            colors.normalColor = new Color(1f, 1f, 1f, i == selected ? 0.9f : 0f);
            colors.highlightedColor = new Color(1f, 1f, 1f, i == selected ? 1f : 0.3f);
            colors.selectedColor = colors.normalColor;
            colors.pressedColor = new Color(1f, 1f, 1f, 0.6f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
        }
    }

    private void ClosePopup()
    {
        if (openPopup == null)
            return;

        Destroy(openPopup);
        openPopup = null;
    }

    // ------------------------------------------------------------------ hoi lai khi khoi phuc mac dinh

    private void BuildConfirm(RectTransform root)
    {
        var overlay = NewImage("ResetConfirm", root, null, new Color(0f, 0f, 0f, 0.45f));
        overlay.raycastTarget = true;
        Stretch(overlay.rectTransform);
        confirmGroup = overlay.gameObject.AddComponent<CanvasGroup>();

        var box = NewImage("Box", overlay.rectTransform, TetUISprites.Plaque, Color.white);
        box.type = Image.Type.Sliced;
        Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 340f));
        var b = box.rectTransform;

        var warning = NewImage("Warning", b, TetUIIcons.Warning, Gold);
        Place(warning.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(64f, 58f));

        var title = NewText("Title", b, 36, Gold, TextAnchor.MiddleCenter);
        title.fontStyle = FontStyle.Bold;
        title.text = "KHÔI PHỤC MẶC ĐỊNH?";
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -78f), new Vector2(600f, 50f));

        var message = NewText("Message", b, 26, Cream, TextAnchor.MiddleCenter);
        message.text = "Mọi thiết lập sẽ được đưa về\ngiá trị ban đầu.";
        Place(message.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(600f, 80f));

        var yes = CreateFancyButton(b, "Đồng ý", null, ApplyRed, new Vector2(220f, 64f), () =>
        {
            pending = GameSettings.Defaults();
            RefreshAll();
            PreviewAudio();
            SetConfirmVisible(false);
        });
        Place(yes, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-130f, 62f), new Vector2(220f, 64f));

        var no = CreateFancyButton(b, "Hủy", null, ButtonRed, new Vector2(220f, 64f), () => SetConfirmVisible(false));
        Place(no, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(130f, 62f), new Vector2(220f, 64f));
        confirmCancelButton = no.GetComponent<Button>();

        // Mai vang goc
        var flower = NewImage("Flower", b, TetUISprites.MaiFlower, Color.white);
        Place(flower.rectTransform, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-20f, 24f), new Vector2(54f, 54f));
        var flower2 = NewImage("Flower", b, TetUISprites.MaiFlower, Color.white);
        Place(flower2.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(22f, 20f), new Vector2(40f, 40f));
    }

    private void SetConfirmVisible(bool visible)
    {
        ClosePopup();
        SetGroupVisible(confirmGroup, visible);

        if (visible)
            EventSystem.current?.SetSelectedGameObject(confirmCancelButton.gameObject);
    }

    // ------------------------------------------------------------------ helper

    private RectTransform CreateFancyButton(RectTransform parent, string text, Sprite icon, Color color,
        Vector2 size, UnityAction onClick)
    {
        var fill = NewImage("Button_" + text, parent, TetUIIcons.RoundRect, color);
        fill.type = Image.Type.Sliced;
        fill.raycastTarget = true;
        fill.rectTransform.sizeDelta = size;

        var outline = NewImage("Outline", fill.rectTransform, TetUIIcons.RoundRectOutline, Gold);
        outline.type = Image.Type.Sliced;
        Stretch(outline.rectTransform);

        var (_, label) = AddIconLabel(fill.rectTransform, icon, text, 29, Cream, 28f);
        label.fontStyle = FontStyle.Bold;

        var button = AddButton(fill, onClick);
        var colors = button.colors;
        colors.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        button.colors = colors;
        return fill.rectTransform;
    }

    /// <summary>Icon (co the khong co) + chu, ca cum nam giua o cha.</summary>
    private (Image icon, Text label) AddIconLabel(RectTransform parent, Sprite iconSprite, string text, int fontSize,
        Color color, float iconSize)
    {
        var row = NewRect("Content", parent);
        Stretch(row);

        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        Image icon = null;
        if (iconSprite != null)
        {
            icon = NewImage("Icon", row, iconSprite, color);
            icon.preserveAspect = true;
            var element = icon.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = iconSize;
            element.preferredHeight = iconSize;
        }

        var label = NewText("Label", row, fontSize, color, TextAnchor.MiddleCenter);
        label.text = text;
        return (icon, label);
    }

    private static Button AddButton(Image target, UnityAction onClick)
    {
        var button = target.gameObject.AddComponent<Button>();
        button.targetGraphic = target;
        button.onClick.AddListener(onClick);

        var nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        return button;
    }

    private static void SetGroupVisible(CanvasGroup group, bool visible)
    {
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text NewText(string name, Transform parent, int size, Color color, TextAnchor alignment)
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
        shadow.effectColor = new Color(0.12f, 0f, 0f, 0.75f);
        shadow.effectDistance = new Vector2(1.5f, -2f);
        return text;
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
}
