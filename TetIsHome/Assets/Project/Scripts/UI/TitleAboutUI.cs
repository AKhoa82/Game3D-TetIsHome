using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Title-screen credits, reusing the game's lacquer, gold and mai-flower UI.</summary>
public sealed class TitleAboutUI : MonoBehaviour, ICancelHandler
{
    static readonly Color Gold = new Color(1f, .84f, .42f);
    static readonly Color Cream = new Color(1f, .95f, .84f);
    CanvasGroup group;
    RectTransform panel;
    TitleMenuButton back;
    Button close;
    Action onClosed;
    Font font;
    bool open;
    float entrance;
    public bool IsOpen => open;
    public Button BackButton => back.Button;

    public static TitleAboutUI Create(Transform parent, Font font, Action closed)
    {
        var obj = new GameObject("AboutScreen", typeof(RectTransform), typeof(CanvasGroup));
        obj.transform.SetParent(parent, false);
        var root = obj.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        var about = obj.AddComponent<TitleAboutUI>();
        about.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        about.onClosed = closed; about.Build();
        obj.SetActive(false); return about;
    }
    public void Open()
    {
        if (open) return;
        open = true; entrance = 0;
        gameObject.SetActive(true); group.alpha = 0;
        group.interactable = group.blocksRaycasts = true;
        UIState.OpenMenu();
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        back.ResetEntrance(); back.PlayEntrance(.05f);
        EventSystem.current?.SetSelectedGameObject(back.Button.gameObject);
    }
    public void Close()
    {
        if (!open) return;
        open = false; group.alpha = 0; group.interactable = group.blocksRaycasts = false;
        UIState.CloseMenu(); gameObject.SetActive(false); onClosed?.Invoke();
    }
    public void OnCancel(BaseEventData eventData) { if (open) { Close(); eventData.Use(); } }
    void Update()
    {
        if (!open) return;
        entrance = Mathf.Clamp01(entrance + Time.unscaledDeltaTime / .18f);
        float eased = Mathf.SmoothStep(0, 1, entrance);
        group.alpha = eased; panel.localScale = Vector3.one * Mathf.Lerp(.97f, 1, eased);
        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)) Close();
    }
    void OnDestroy() { if (open) { open = false; UIState.CloseMenu(); } }

    void Build()
    {
        group = GetComponent<CanvasGroup>(); group.alpha = 0;
        group.interactable = group.blocksRaycasts = false;
        var dim = Image("Backdrop", transform, null, new Color(.025f, .009f, .008f, .82f));
        dim.raycastTarget = true;
        dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
        dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;

        var frame = Image("AboutCard", transform, TetUISprites.Plaque, new Color(.72f, .63f, .63f));
        panel = frame.rectTransform; panel.sizeDelta = new Vector2(1080, 740);
        var halo = Image("Halo", transform, TetUISprites.Glow, new Color(1f, .76f, .31f, .16f));
        halo.rectTransform.sizeDelta = new Vector2(1132, 792);
        halo.transform.SetSiblingIndex(frame.transform.GetSiblingIndex());
        Flower("MaiTopLeft", new Vector2(-438, 278), 76, .25f, -15);
        Flower("MaiTopRight", new Vector2(440, 265), 55, .18f, 18);
        Flower("MaiBottomLeft", new Vector2(-448, -278), 48, .14f, 12);
        Flower("MaiBottomRight", new Vector2(430, -270), 80, .20f, -12);
        Flower("Emblem", new Vector2(0, 310), 52, 1, 0);

        Text("Heading", panel, "GIỚI THIỆU", 44, Gold, new Vector2(0, 248), new Vector2(800, 66));
        Text("GameTitle", panel, "TẾT VỀ – ĐƯỜNG VỀ NHÀ", 32, Cream, new Vector2(0, 186), new Vector2(900, 48));
        Text("Tagline", panel, "Một chuyến trở về, một cái Tết để nhớ.", 21, new Color(1f, .92f, .78f, .8f), new Vector2(0, 142), new Vector2(900, 34));
        var rule = Image("GoldDivider", panel, null, new Color(1f, .84f, .42f, .35f));
        rule.rectTransform.sizeDelta = new Vector2(900, 1.5f); rule.rectTransform.anchoredPosition = new Vector2(0, 101);
        Text("TeamHeading", panel, "NHÓM THỰC HIỆN", 19, Gold, new Vector2(0, 61), new Vector2(800, 32));
        var header = Rect("ColumnHeaders", panel, new Vector2(920, 26)); header.anchoredPosition = new Vector2(0, 19);
        var names = Text("NameHeader", header, "HỌ VÀ TÊN", 16, new Color(1f, .84f, .42f, .7f), new Vector2(-115, 0), new Vector2(530, 26));
        names.alignment = TextAnchor.MiddleLeft;
        var ids = Text("IdHeader", header, "MSSV", 16, new Color(1f, .84f, .42f, .7f), new Vector2(325, 0), new Vector2(200, 26));
        ids.alignment = TextAnchor.MiddleRight;
        Member(1, "2312647", "Lê Anh Khoa", -42);
        Member(2, "2314288", "Trần Thị Phương Trang", -115);
        Member(3, "2312663", "Đỗ Đặng Diệu Linh", -188);

        back = TitleMenuButton.Create(panel, "Quay lại", font, 28, 68, Close);
        var backRect = (RectTransform)back.transform;
        backRect.anchorMin = backRect.anchorMax = new Vector2(.5f, .5f);
        backRect.anchoredPosition = new Vector2(0, -294); backRect.sizeDelta = new Vector2(340, 68);
        var x = Image("CloseButton", panel, null, new Color(1f, .84f, .42f, .08f));
        x.raycastTarget = true; x.rectTransform.sizeDelta = new Vector2(48, 48); x.rectTransform.anchoredPosition = new Vector2(478, 308);
        close = x.gameObject.AddComponent<Button>(); close.targetGraphic = x;
        close.onClick.AddListener(Close);
        Text("CloseGlyph", x.transform, "×", 34, Gold, Vector2.zero, new Vector2(48, 48));
        back.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = close, selectOnDown = close, selectOnRight = close };
        close.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = back.Button, selectOnDown = back.Button, selectOnLeft = back.Button };
        Text("BackHint", panel, "ESC / B · Quay lại", 16, new Color(1f, .92f, .78f, .6f), new Vector2(0, -350), new Vector2(600, 24));
    }
    void Member(int number, string id, string fullName, float y)
    {
        var border = Image("Member_" + number.ToString("00"), panel, null, new Color(1f, .84f, .42f, .22f));
        border.rectTransform.sizeDelta = new Vector2(920, 64); border.rectTransform.anchoredPosition = new Vector2(0, y);
        var fill = Image("RowFill", border.transform, null, new Color(.25f, .025f, .018f, .94f)); fill.rectTransform.sizeDelta = new Vector2(918, 62);
        Text("Index", border.transform, number.ToString("00"), 20, new Color(1f, .84f, .42f, .55f), new Vector2(-416, 0), new Vector2(52, 48));
        var name = Text("FullName", border.transform, fullName, 30, Cream, new Vector2(-115, 0), new Vector2(530, 52));
        name.alignment = TextAnchor.MiddleLeft;
        var student = Text("StudentId", border.transform, id, 28, Gold, new Vector2(325, 0), new Vector2(200, 52));
        student.alignment = TextAnchor.MiddleRight;
    }
    void Flower(string name, Vector2 position, float size, float alpha, float rotation)
    {
        var flower = Image(name, panel, TetUISprites.MaiFlower, new Color(1, 1, 1, alpha));
        flower.rectTransform.anchoredPosition = position; flower.rectTransform.sizeDelta = Vector2.one * size;
        flower.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
    }
    static RectTransform Rect(string name, Transform parent, Vector2 size)
    {
        var obj = new GameObject(name, typeof(RectTransform)); obj.transform.SetParent(parent, false);
        var rect = obj.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.sizeDelta = size; return rect;
    }
    static Image Image(string name, Transform parent, Sprite sprite, Color color)
    {
        var image = Rect(name, parent, Vector2.zero).gameObject.AddComponent<Image>(); image.sprite = sprite;
        if (sprite != null && sprite.border.sqrMagnitude > 0) image.type = UnityEngine.UI.Image.Type.Sliced;
        image.color = color; image.raycastTarget = false; return image;
    }
    Text Text(string name, Transform parent, string value, int size, Color color, Vector2 position, Vector2 dimensions)
    {
        var rect = Rect(name, parent, dimensions); rect.anchoredPosition = position;
        var label = rect.gameObject.AddComponent<Text>(); label.text = value; label.font = font; label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter; label.color = color; label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate; label.supportRichText = false;
        return label;
    }
}
