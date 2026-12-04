using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Nut menu phong cach Tet: bang son mai do vien vang, khi duoc chon thi
/// phong to nhe, toa sang vang va hien hai bong hoa mai xoay hai ben chu.
/// Re chuot vao nut = chon nut, nen chuot va ban phim/tay cam dung chung mot trang thai.
/// </summary>
[RequireComponent(typeof(Button))]
public class TitleMenuButton : MonoBehaviour,
    ISelectHandler, IDeselectHandler,
    IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler
{
    private static readonly Color PlaqueNormal = new Color(0.80f, 0.74f, 0.74f, 1f);
    private static readonly Color LabelNormal = new Color(1f, 0.84f, 0.43f, 1f);
    private static readonly Color LabelSelected = new Color(1f, 0.96f, 0.84f, 1f);

    private Button button;
    private CanvasGroup group;
    private RectTransform content;
    private Image plaque;
    private Image glow;
    private Text label;
    private RectTransform maiLeft;
    private RectTransform maiRight;
    private Image maiLeftImage;
    private Image maiRightImage;
    private Image icon;
    private const float IconGap = 12f;

    private float highlight;
    private float highlightTarget;
    private float press;
    private bool pointerDown;

    private float entrance = 0f;
    private float entranceDelay = float.PositiveInfinity;

    public Button Button => button;

    /// <summary>Them icon ben trai chu (vd banh rang cho nut Cai dat). Icon doi mau theo chu.</summary>
    public void SetIcon(Sprite sprite, float size)
    {
        if (icon == null)
        {
            icon = AddImage("Icon", content, sprite, Image.Type.Simple);
            icon.preserveAspect = true;
            var rect = icon.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        }

        icon.sprite = sprite;
        icon.rectTransform.sizeDelta = new Vector2(size, size);
        Apply();
    }

    public static TitleMenuButton Create(Transform parent, string text, Font font, int fontSize,
        float height, UnityAction onClick)
    {
        var root = new GameObject("Button_" + text, typeof(RectTransform), typeof(Image), typeof(Button));
        root.transform.SetParent(parent, false);
        root.AddComponent<LayoutElement>().preferredHeight = height;

        // Image trong suot o goc chi de nhan chuot
        var hitArea = root.GetComponent<Image>();
        hitArea.color = new Color(1f, 1f, 1f, 0f);

        var btn = root.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.targetGraphic = hitArea;
        btn.onClick.AddListener(onClick);

        var item = root.AddComponent<TitleMenuButton>();
        item.button = btn;
        item.group = root.AddComponent<CanvasGroup>();
        item.group.alpha = 0f;

        // Content: phan duoc phong to / truot vao, de LayoutGroup khong ghi de
        var contentGO = new GameObject("Content", typeof(RectTransform));
        contentGO.transform.SetParent(root.transform, false);
        item.content = contentGO.GetComponent<RectTransform>();
        Stretch(item.content, 0f);

        item.glow = AddImage("Glow", item.content, TetUISprites.Glow, Image.Type.Sliced);
        Stretch(item.glow.rectTransform, -TetUISprites.GlowSpread);
        item.glow.color = new Color(1f, 1f, 1f, 0f);

        item.plaque = AddImage("Plaque", item.content, TetUISprites.Plaque, Image.Type.Sliced);
        Stretch(item.plaque.rectTransform, 0f);
        item.plaque.color = PlaqueNormal;

        var labelGO = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelGO.transform.SetParent(item.content, false);
        Stretch(labelGO.GetComponent<RectTransform>(), 0f);
        item.label = labelGO.GetComponent<Text>();
        item.label.font = font;
        item.label.fontSize = fontSize;
        item.label.alignment = TextAnchor.MiddleCenter;
        item.label.color = LabelNormal;
        item.label.text = text;
        item.label.raycastTarget = false;
        var shadow = labelGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.16f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -3f);

        float flowerSize = Mathf.Round(height * 0.46f);
        item.maiLeftImage = AddImage("MaiLeft", item.content, TetUISprites.MaiFlower, Image.Type.Simple);
        item.maiRightImage = AddImage("MaiRight", item.content, TetUISprites.MaiFlower, Image.Type.Simple);
        item.maiLeft = item.maiLeftImage.rectTransform;
        item.maiRight = item.maiRightImage.rectTransform;
        foreach (var mai in new[] { item.maiLeft, item.maiRight })
        {
            mai.anchorMin = mai.anchorMax = new Vector2(0.5f, 0.5f);
            mai.sizeDelta = new Vector2(flowerSize, flowerSize);
            mai.localScale = Vector3.zero;
        }

        return item;
    }

    /// <summary>Truot vao tu ben phai sau khoang tre delay (giay).</summary>
    public void PlayEntrance(float delay)
    {
        entrance = 0f;
        entranceDelay = Mathf.Max(0f, delay);
    }

    /// <summary>An nut, cho lan PlayEntrance tiep theo.</summary>
    public void ResetEntrance()
    {
        entrance = 0f;
        entranceDelay = float.PositiveInfinity;
        highlight = highlightTarget = 0f;
        Apply();
    }

    public void OnSelect(BaseEventData eventData) => highlightTarget = 1f;

    public void OnDeselect(BaseEventData eventData) => highlightTarget = 0f;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.IsInteractable() && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    public void OnPointerDown(PointerEventData eventData) => pointerDown = true;

    public void OnPointerUp(PointerEventData eventData) => pointerDown = false;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        highlight = Mathf.MoveTowards(highlight, highlightTarget, dt * 6f);
        press = Mathf.MoveTowards(press, pointerDown ? 1f : 0f, dt * 12f);

        if (entranceDelay > 0f)
            entranceDelay -= dt;
        else
            entrance = Mathf.MoveTowards(entrance, 1f, dt * 3f);

        Apply();
    }

    private void Apply()
    {
        float h = Mathf.SmoothStep(0f, 1f, highlight);
        float e = EaseOutBack(entrance);

        group.alpha = Mathf.Clamp01(entrance * 1.5f);
        content.anchoredPosition = new Vector2((1f - e) * 90f, 0f);
        content.localScale = Vector3.one * ((1f + 0.06f * h) * (1f - 0.05f * press));

        plaque.color = Color.Lerp(PlaqueNormal, Color.white, h);
        label.color = Color.Lerp(LabelNormal, LabelSelected, h);

        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 3f);
        glow.color = new Color(1f, 1f, 1f, h * pulse);

        // Co icon: dat icon + chu thanh mot cum nam giua nut
        float textWidth = label.preferredWidth;
        float iconWidth = icon != null ? icon.rectTransform.sizeDelta.x + IconGap : 0f;
        if (icon != null)
        {
            float total = textWidth + iconWidth;
            icon.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + icon.rectTransform.sizeDelta.x * 0.5f, 2f);
            label.rectTransform.offsetMin = new Vector2(iconWidth, label.rectTransform.offsetMin.y);
            label.rectTransform.offsetMax = new Vector2(0f, label.rectTransform.offsetMax.y);
            icon.color = label.color;
        }

        // Hai bong hoa mai hai ben chu, xoay cham nguoc chieu nhau
        float half = (textWidth + iconWidth) * 0.5f + maiLeft.sizeDelta.x * 0.5f + 14f;
        maiLeft.anchoredPosition = new Vector2(-half, 2f);
        maiRight.anchoredPosition = new Vector2(half, 2f);

        float spin = Time.unscaledTime * 35f;
        maiLeft.localRotation = Quaternion.Euler(0f, 0f, spin);
        maiRight.localRotation = Quaternion.Euler(0f, 0f, -spin);
        maiLeft.localScale = maiRight.localScale = Vector3.one * h;
        maiLeftImage.color = maiRightImage.color = new Color(1f, 1f, 1f, h);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private static Image AddImage(string objectName, Transform parent, Sprite sprite, Image.Type type)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = type;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect, float outset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(outset, outset);
        rect.offsetMax = new Vector2(-outset, -outset);
    }
}
