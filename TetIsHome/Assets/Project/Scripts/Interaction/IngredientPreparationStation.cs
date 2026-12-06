using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>Preparation menu attached to the sink counter in grandma's kitchen.</summary>
public class IngredientPreparationStation : Interactable
{
    private static readonly string[] Ids = { "dong_leaf", "gao_nep", "dau_xanh", "thit_ba_chi" };
    private static readonly string[] Names = { "Lá dong", "Gạo nếp", "Đậu xanh", "Thịt ba chỉ" };
    private static readonly Color Gold = new Color(1f, 0.82f, 0.42f);
    private static readonly Color Brown = new Color(0.34f, 0.13f, 0.08f);

    private GameObject canvasRoot;
    private Font font;
    private Text title;
    private Text status;
    private Text instructions;
    private Text actionLabel;
    private InputField quantityInput;
    private Button actionButton;
    private Button minusButton;
    private Button plusButton;
    private readonly Button[] itemButtons = new Button[4];
    private int selected;
    private int quantity = 1;
    private bool open;
    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private float nextRefresh;

    public override string GetPrompt() => "Sơ chế nguyên liệu tại bồn rửa";

    public override void Interact(GameObject player)
    {
        if (player == null || open || UIState.BlocksGameplayInput ||
            BanhIngredientCarry.ItemId != null || WovenMatQuestState.IsCarried) return;
        Open();
    }

    private void Awake()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        BuildUI();
        canvasRoot.SetActive(false);
        IngredientPreparationState.OnChanged += Refresh;
    }

    private void OnDestroy()
    {
        IngredientPreparationState.OnChanged -= Refresh;
        Close();
        if (canvasRoot != null) Destroy(canvasRoot);
    }

    private void Update()
    {
        if (!open) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            Refresh();
        }
    }

    private void Open()
    {
        open = true;
        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        UIState.OpenMenu();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();
        canvasRoot.SetActive(true);
        Refresh();
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        canvasRoot.SetActive(false);
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        UIState.CloseMenu();
    }

    private void Select(int index)
    {
        selected = index;
        quantity = 1;
        Refresh();
    }

    private void ChangeQuantity(int delta)
    {
        quantity = Mathf.Clamp(quantity + delta, 1,
            Mathf.Max(1, InventoryManager.Instance.Count(Ids[selected])));
        Refresh();
    }

    private void ParseQuantity(string value)
    {
        if (int.TryParse(value, out int parsed))
            quantity = Mathf.Clamp(parsed, 1,
                Mathf.Max(1, InventoryManager.Instance.Count(Ids[selected])));
        Refresh();
    }

    private void Act()
    {
        string id = Ids[selected];
        bool success = IngredientPreparationState.Stage(id) == 0
            ? IngredientPreparationState.Begin(id, quantity)
            : IngredientPreparationState.Advance(id);
        if (!success)
            InventoryUI.Instance?.ShowToast(null, "Chưa thể sơ chế. Hãy kiểm tra số lượng hoặc thời gian ngâm.");
        Refresh();
    }

    private void Refresh()
    {
        if (!open || status == null) return;
        string id = Ids[selected];
        int owned = InventoryManager.Instance.Count(id);
        int pending = IngredientPreparationState.Pending(id);
        int prepared = IngredientPreparationState.Prepared(id);
        int stage = IngredientPreparationState.Stage(id);
        int wait = IngredientPreparationState.SecondsUntilReady(id);
        quantity = Mathf.Clamp(quantity, 1, Mathf.Max(1, owned));
        quantityInput.SetTextWithoutNotify(quantity.ToString());
        quantityInput.interactable = stage == 0 && owned > 0;
        minusButton.interactable = stage == 0 && quantity > 1;
        plusButton.interactable = stage == 0 && quantity < owned;
        title.text = Names[selected];
        status.text = $"Trong túi: {owned}     Đang sơ chế: {pending}     Đã sẵn sàng: {prepared}";
        for (int i = 0; i < itemButtons.Length; i++)
        {
            var colors = itemButtons[i].colors;
            colors.normalColor = i == selected ? Gold : Color.white;
            itemButtons[i].colors = colors;
        }

        if (stage == 0)
        {
            instructions.text = id == "gao_nep" || id == "dau_xanh"
                ? "Chọn số lượng rồi ngâm tại bồn rửa. 1 món trong túi thành 1 phần để gói."
                : id == "dong_leaf"
                    ? "Chọn số lá, rửa tại bồn rửa rồi lau sạch. Mỗi lá thành 1 lá dùng để gói."
                    : "Chọn số miếng, rửa tại bồn rửa rồi ướp. Mỗi miếng thành 1 miếng dùng để gói.";
            actionLabel.text = id == "gao_nep" || id == "dau_xanh" ? "Bắt đầu ngâm" : "Rửa nguyên liệu";
            actionButton.interactable = owned > 0;
        }
        else
        {
            instructions.text = wait > 0
                ? $"Đang ngâm {pending} phần. Còn {wait} giây. Có thể thoát và quay lại sau."
                : id == "gao_nep" || id == "dau_xanh"
                    ? $"{pending} phần đã ngâm xong. Vớt ra để dùng."
                    : id == "dong_leaf"
                        ? $"Đã rửa {pending} lá. Lau sạch để dùng."
                        : $"Đã rửa {pending} miếng thịt. Ướp để dùng.";
            actionLabel.text = id == "gao_nep" || id == "dau_xanh"
                ? "Vớt ra" : id == "dong_leaf" ? "Lau sạch lá" : "Ướp thịt";
            actionButton.interactable = wait == 0;
        }
    }

    private void BuildUI()
    {
        canvasRoot = new GameObject("IngredientPreparationUI", typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var dim = Image("Dim", canvasRoot.transform, new Color(0f, 0f, 0f, 0.7f));
        Stretch(dim.rectTransform);
        var panel = Image("Panel", dim.transform, new Color(0.16f, 0.055f, 0.035f, 0.97f));
        Place(panel.rectTransform, 0, 0, 870, 560);

        Text("SƠ CHẾ NGUYÊN LIỆU", panel.transform, 34, Gold, 0, 220, 800, 50);
        Button("X", panel.transform, 345, 220, 60, 55, Close);
        for (int i = 0; i < Ids.Length; i++)
        {
            int index = i;
            itemButtons[i] = Button(Names[i], panel.transform, -300 + i * 200, 135,
                180, 55, () => Select(index));
        }

        title = Text("", panel.transform, 30, Gold, 0, 60, 800, 45);
        status = Text("", panel.transform, 23, Color.white, 0, 10, 800, 45);
        Text("Số lượng muốn sơ chế", panel.transform, 23, Color.white, -175, -58, 260, 45);
        minusButton = Button("−", panel.transform, 45, -58, 55, 55, () => ChangeQuantity(-1));
        var inputImage = Image("Quantity", panel.transform, new Color(0.95f, 0.87f, 0.71f));
        Place(inputImage.rectTransform, 115, -58, 75, 55);
        var inputText = Text("1", inputImage.transform, 26, Brown, 0, 0, 65, 45);
        quantityInput = inputImage.gameObject.AddComponent<InputField>();
        quantityInput.textComponent = inputText;
        quantityInput.contentType = InputField.ContentType.IntegerNumber;
        quantityInput.onEndEdit.AddListener(ParseQuantity);
        plusButton = Button("+", panel.transform, 185, -58, 55, 55, () => ChangeQuantity(1));
        instructions = Text("", panel.transform, 22, Color.white, 0, -137, 790, 70);
        actionButton = Button("", panel.transform, 0, -220, 270, 65, Act);
        actionLabel = actionButton.GetComponentInChildren<Text>();
    }

    private Image Image(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private Text Text(string value, Transform parent, int size, Color color,
        float x, float y, float width, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = value;
        label.color = color;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        Place(go.GetComponent<RectTransform>(), x, y, width, height);
        return label;
    }

    private Button Button(string label, Transform parent, float x, float y,
        float width, float height, UnityEngine.Events.UnityAction onClick)
    {
        var image = Image("Button", parent, new Color(0.88f, 0.74f, 0.49f));
        Place(image.rectTransform, x, y, width, height);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        Text(label, image.transform, 23, Brown, 0, 0, width - 8, height - 5);
        return button;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }
}
