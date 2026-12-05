using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Giao dien tui do phong cach Tet (bang son mai do vien vang giong menu).
/// Nhan [I] de mo/dong, [Esc] de dong. Mo tui do se tam dung game va hien chuot.
/// Tu tao khi game chay, khong can dat vao Scene. Kem thong bao "Nhan duoc ..." o goc phai.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public static InventoryUI Instance { get; private set; }

    [Header("Font (de trong = font mac dinh)")]
    [SerializeField] private Font font;

    [Header("Thong bao nhat do")]
    [SerializeField] private float toastSeconds = 2.2f;
    [SerializeField] private float fadeSeconds = 0.2f;

    private static readonly Color Gold = new Color(1f, 0.85f, 0.42f, 1f);
    private static readonly Color PanelColor = new Color(0.05f, 0.03f, 0.02f, 0.55f);
    private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color SlotEmptyColor = new Color(0.45f, 0.36f, 0.36f, 0.55f);
    private static readonly Color SlotFilledColor = new Color(0.80f, 0.74f, 0.74f, 1f);
    private static readonly Color MutedText = new Color(1f, 1f, 1f, 0.62f);
    private static readonly Color DarkText = new Color(0.30f, 0.04f, 0.03f, 1f);
    private static readonly Color WarnColor = new Color(1f, 0.55f, 0.45f, 1f);

    private const int Columns = 5;
    private const float SlotSize = 104f;
    private const float SlotGap = 12f;

    private class SlotView
    {
        public Button button;
        public Image glow;
        public Image plaque;
        public Image icon;
        public Text letter;
        public Text count;
        public ItemData item;
    }

    private class TabView
    {
        public string label;
        public ItemType? filter;
        public Image background;
        public Text text;
    }

    public bool IsOpen { get; private set; }

    private GameObject windowRoot;
    private GameObject guideButtonRoot;
    private GameObject guidePanelRoot;
    private bool guideOpen;
    private bool wasSeated;
    private Text coinsText;
    private Text emptyText;
    private readonly List<SlotView> slotViews = new List<SlotView>();
    private readonly List<TabView> tabs = new List<TabView>();
    private TabView currentTab;

    private GameObject detailRoot;
    private Image detailIcon;
    private Text detailLetter;
    private Text detailName;
    private Text detailType;
    private Text detailDescription;
    private Button useButton;
    private Text useButtonLabel;
    private string equippedItemId;

    public string EquippedIngredientId => BanhIngredientCarry.ItemId ??
        (BanhChungRecipe.IsIngredient(equippedItemId) &&
        InventoryManager.Instance.Has(equippedItemId) ? equippedItemId : null);

    public void HoldIngredient(string itemId)
    {
        if (BanhIngredientCarry.ItemId != null || WovenMatQuestState.IsCarried)
            return;
        if (BanhChungRecipe.IsIngredient(itemId) && InventoryManager.Instance.Has(itemId))
        {
            equippedItemId = itemId;
            BanhIngredientHandVisual.ShowOnPlayer(itemId);
        }
    }

    public void ClearHeldIngredient()
    {
        if (BanhChungRecipe.IsIngredient(equippedItemId))
        {
            equippedItemId = null;
            BanhIngredientHandVisual.ShowOnPlayer(null);
        }
    }

    private CanvasGroup toastGroup;
    private Image toastIcon;
    private Text toastLetter;
    private Text toastText;
    private readonly Queue<(ItemData item, string message)> toastQueue = new Queue<(ItemData, string)>();
    private Coroutine toastRoutine;

    private string selectedId;
    private float previousTimeScale = 1f;
    private InventoryManager inventory;

    // ------------------------------------------------------------------ khoi tao

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null || FindFirstObjectByType<InventoryUI>() != null)
            return;

        new GameObject("InventoryUI").AddComponent<InventoryUI>();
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
        windowRoot.SetActive(false);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        inventory = InventoryManager.Instance;
        inventory.OnChanged += HandleInventoryChanged;
        inventory.OnItemAdded += HandleItemAdded;
        inventory.OnInventoryFull += HandleInventoryFull;
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        if (guideOpen)
            CloseGuide();
        if (IsOpen)
            Close();

        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (inventory != null)
        {
            inventory.OnChanged -= HandleInventoryChanged;
            inventory.OnItemAdded -= HandleItemAdded;
            inventory.OnInventoryFull -= HandleInventoryFull;
        }

        Instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (guideOpen)
            CloseGuide();
        if (IsOpen)
            Close();
        if (EquippedIngredientId != null)
            StartCoroutine(RestoreHeldVisual());
    }

    private IEnumerator RestoreHeldVisual()
    {
        for (int frame = 0; frame < 60 && EquippedIngredientId != null; frame++)
        {
            if (FindFirstObjectByType<PlayerSeating>() != null)
            {
                BanhIngredientHandVisual.ShowOnPlayer(EquippedIngredientId);
                yield break;
            }
            yield return null;
        }
    }

    // ------------------------------------------------------------------ mo / dong

    private void Update()
    {
        bool seated = FindFirstObjectByType<PlayerSeating>()?.IsSitting == true;
        if (seated && !wasSeated)
            EnsureEventSystem();
        wasSeated = seated;
        if (guideOpen && !seated)
            CloseGuide();
        guideButtonRoot.SetActive(seated && !guideOpen && !UIState.IsMenuOpen);

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (guideOpen && keyboard.escapeKey.wasPressedThisFrame)
        {
            CloseGuide();
            return;
        }

        if (keyboard.iKey.wasPressedThisFrame)
        {
            if (IsOpen)
                Close();
            else
                Open();
        }
        else if (IsOpen && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // F9 (chi khi test): them moi loai vat pham mau trong Resources/Items
        if (keyboard.f9Key.wasPressedThisFrame)
        {
            foreach (var item in new List<ItemData>(ItemDatabase.All))
                InventoryManager.Instance.Add(item, item.maxStack > 1 ? 3 : 1);
        }
#endif
    }

    /// <summary>Chi mo khi dang choi: co Player dang dieu khien, con song, game khong bi pause.</summary>
    private static bool CanOpen()
    {
        if (UIState.IsMenuOpen || Time.timeScale <= 0f)
            return false;

        var player = FindFirstObjectByType<PlayerMovement>();
        return player != null && player.isActiveAndEnabled && GameSession.Instance.Health > 0;
    }

    public void Open()
    {
        if (IsOpen || !CanOpen())
            return;

        IsOpen = true;
        UIState.OpenMenu();

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        EnsureEventSystem();
        windowRoot.SetActive(true);
        Refresh();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        windowRoot.SetActive(false);

        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        bool seated = FindFirstObjectByType<PlayerSeating>()?.IsSitting == true;
        Cursor.lockState = seated ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = seated;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        UIState.CloseMenu();
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindFirstObjectByType<EventSystem>() != null)
            return;

        var esGO = new GameObject("EventSystem");
        esGO.AddComponent<EventSystem>();
        esGO.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ------------------------------------------------------------------ cap nhat noi dung

    private void HandleInventoryChanged()
    {
        if (equippedItemId != null && !InventoryManager.Instance.Has(equippedItemId))
        {
            if (BanhChungRecipe.IsIngredient(equippedItemId))
                BanhIngredientHandVisual.ShowOnPlayer(null);
            equippedItemId = null;
        }
        if (IsOpen)
            Refresh();
    }

    private void Refresh()
    {
        if (inventory == null)
            inventory = InventoryManager.Instance;

        coinsText.text = "Tiền: <color=#FFD86B>" + GameSession.Instance.Coins + "</color> xu";

        foreach (var tab in tabs)
        {
            bool active = tab == currentTab;
            tab.background.color = active ? Gold : PanelColor;
            tab.text.color = active ? DarkText : Color.white;
        }

        // Loc theo tab
        var shown = new List<InventorySlot>();
        foreach (var slot in inventory.Slots)
        {
            if (currentTab.filter == null || slot.item.type == currentTab.filter.Value)
                shown.Add(slot);
        }

        // Giu lua chon cu neu con, khong thi chon o dau tien
        bool selectedStillShown = false;
        foreach (var slot in shown)
        {
            if (slot.item.id == selectedId)
            {
                selectedStillShown = true;
                break;
            }
        }

        if (!selectedStillShown)
            selectedId = shown.Count > 0 ? shown[0].item.id : null;

        for (int i = 0; i < slotViews.Count; i++)
        {
            var view = slotViews[i];
            var slot = i < shown.Count ? shown[i] : null;
            view.item = slot?.item;

            bool filled = slot != null;
            view.button.interactable = filled;
            view.plaque.color = filled ? SlotFilledColor : SlotEmptyColor;
            view.glow.enabled = filled && slot.item.id == selectedId;
            view.count.text = filled && slot.count > 1 ? "x" + slot.count : "";
            SetIcon(view.icon, view.letter, slot?.item);
        }

        emptyText.gameObject.SetActive(shown.Count == 0);
        RefreshDetail(selectedId != null ? ItemDatabase.Get(selectedId) : null);
    }

    private void RefreshDetail(ItemData item)
    {
        detailRoot.SetActive(item != null);
        if (item == null)
            return;

        SetIcon(detailIcon, detailLetter, item);
        int count = inventory.Count(item.id);
        detailName.text = item.DisplayName + (count > 1 ? "  <color=#FFFFFF>x" + count + "</color>" : "");
        detailType.text = item.TypeLabel;
        detailDescription.text = item.description;

        bool isIngredient = BanhChungRecipe.IsIngredient(item.id);
        useButton.gameObject.SetActive(item.CanUse || isIngredient);
        useButtonLabel.text = isIngredient ? "Cầm để gói" : "Sử dụng";
    }

    /// <summary>Co icon thi hien icon, khong thi ve vong tron vang + chu cai dau cua ten.</summary>
    private static void SetIcon(Image icon, Text letter, ItemData item)
    {
        if (item == null)
        {
            icon.enabled = false;
            letter.text = "";
            return;
        }

        icon.enabled = true;

        if (item.icon != null)
        {
            icon.sprite = item.icon;
            icon.color = Color.white;
            letter.text = "";
        }
        else
        {
            icon.sprite = TetUISprites.Ring;
            icon.color = item.iconColor;
            string name = item.DisplayName;
            letter.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpper();
            letter.color = item.iconColor;
        }
    }

    private void SelectSlot(SlotView view)
    {
        if (view.item == null)
            return;

        selectedId = view.item.id;
        Refresh();
    }

    private void SelectTab(TabView tab)
    {
        currentTab = tab;
        selectedId = null;
        Refresh();
    }

    private void UseSelected()
    {
        if (selectedId == null)
            return;

        var item = ItemDatabase.Get(selectedId);
        if (BanhChungRecipe.IsIngredient(item.id) && inventory.Has(item.id))
        {
            HoldIngredient(item.id);
            Close();
            return;
        }
        if (inventory.Use(item))
            ShowToast(item, "Đã dùng <color=#FFD86B>" + item.DisplayName + "</color>");
    }

    // ------------------------------------------------------------------ thong bao

    private void HandleItemAdded(ItemData item, int amount)
    {
        if (item == null || BanhChungRecipe.IsIngredient(item.id))
            return;

        ShowToast(item, "Nhận được <color=#FFD86B>" + item.DisplayName + "</color>" +
                        (amount > 1 ? " x" + amount : ""));
    }

    private void HandleInventoryFull(ItemData item)
    {
        ShowToast(null, "<color=#FF8C73>Túi đồ đã đầy!</color>");
    }

    /// <summary>Hien thong bao nho o goc phai man hinh. item = null thi khong hien icon.</summary>
    public void ShowToast(ItemData item, string richText)
    {
        toastQueue.Enqueue((item, richText));

        if (toastRoutine == null)
            toastRoutine = StartCoroutine(PlayToasts());
    }

    private IEnumerator PlayToasts()
    {
        while (toastQueue.Count > 0)
        {
            var (item, message) = toastQueue.Dequeue();

            toastText.text = message;
            SetIcon(toastIcon, toastLetter, item);
            toastIcon.gameObject.SetActive(item != null);

            yield return Fade(toastGroup, 1f);
            yield return new WaitForSecondsRealtime(toastSeconds);
            yield return Fade(toastGroup, 0f);
        }

        toastRoutine = null;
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

    // ------------------------------------------------------------------ dung UI

    private void BuildUI()
    {
        var canvasGO = new GameObject("InventoryUI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // tren GuideHUD (50)

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var root = canvasGO.transform;

        BuildToast(root);
        BuildWindow(root);
        BuildBanhGuide(root);
    }

    private void BuildBanhGuide(Transform root)
    {
        var guideButton = CreateImage("BanhGuideButton", root, TetUISprites.Plaque, Color.white);
        guideButton.type = Image.Type.Sliced;
        guideButton.raycastTarget = true;
        Place(guideButton.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-40f, 40f), new Vector2(230f, 64f));
        guideButtonRoot = guideButton.gameObject;
        var buttonLabel = CreateText("Label", guideButton.transform, 27, Gold, TextAnchor.MiddleCenter);
        buttonLabel.fontStyle = FontStyle.Bold;
        buttonLabel.text = "Hướng dẫn";
        Stretch(buttonLabel.rectTransform);
        guideButton.gameObject.AddComponent<Button>().onClick.AddListener(OpenGuide);
        guideButtonRoot.SetActive(false);

        var overlay = CreateImage("BanhGuideOverlay", root, null, new Color(0f, 0f, 0f, .78f));
        Stretch(overlay.rectTransform);
        overlay.raycastTarget = true;
        guidePanelRoot = overlay.gameObject;

        Sprite guideSprite = Resources.Load<Sprite>("huongdangoibanh");
        if (guideSprite != null)
        {
            var guideImage = CreateImage("HuongDanGoiBanh", overlay.transform, guideSprite, Color.white);
            guideImage.preserveAspect = true;
            Stretch(guideImage.rectTransform, 72f);
        }
        else
            Debug.LogError("Thiếu ảnh Resources/huongdangoibanh.png");

        var closeImage = CreateImage("CloseGuide", overlay.transform, TetUISprites.Plaque, Color.white);
        closeImage.type = Image.Type.Sliced;
        closeImage.raycastTarget = true;
        Place(closeImage.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-28f, -28f), new Vector2(64f, 64f));
        var closeLabel = CreateText("X", closeImage.transform, 32, DarkText, TextAnchor.MiddleCenter);
        closeLabel.fontStyle = FontStyle.Bold;
        closeLabel.text = "X";
        Stretch(closeLabel.rectTransform);
        closeImage.gameObject.AddComponent<Button>().onClick.AddListener(CloseGuide);
        guidePanelRoot.SetActive(false);
    }

    private void OpenGuide()
    {
        if (guideOpen || IsOpen || FindFirstObjectByType<PlayerSeating>()?.IsSitting != true)
            return;
        guideOpen = true;
        UIState.OpenMenu();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnsureEventSystem();
        guideButtonRoot.SetActive(false);
        guidePanelRoot.SetActive(true);
    }

    private void CloseGuide()
    {
        if (!guideOpen)
            return;
        guideOpen = false;
        guidePanelRoot.SetActive(false);
        UIState.CloseMenu();
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
        if (FindFirstObjectByType<PlayerSeating>()?.IsSitting != true && !UIState.IsMenuOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void BuildWindow(Transform root)
    {
        // Nen toi phu ca man hinh, chan click xuong game
        var dim = CreateImage("Inventory", root, null, DimColor);
        Stretch(dim.rectTransform);
        dim.raycastTarget = true;
        windowRoot = dim.gameObject;

        // Khung chinh: bang son mai do vien vang
        var window = CreateImage("Window", windowRoot.transform, TetUISprites.Plaque, Color.white);
        window.type = Image.Type.Sliced;
        Place(window.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 760f));
        var w = window.transform;

        // Tieu de + hoa mai
        var mai = CreateImage("Mai", w, TetUISprites.MaiFlower, Color.white);
        PlaceTopLeft(mai.rectTransform, new Vector2(52f, -40f), new Vector2(52f, 52f));

        var title = CreateText("Title", w, 42, Gold, TextAnchor.MiddleLeft);
        title.fontStyle = FontStyle.Bold;
        title.text = "TÚI ĐỒ";
        PlaceTopLeft(title.rectTransform, new Vector2(116f, -38f), new Vector2(400f, 56f));

        coinsText = CreateText("Coins", w, 28, Color.white, TextAnchor.MiddleRight);
        Place(coinsText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -38f), new Vector2(400f, 56f));

        // Tab loc
        AddTab(w, "Tất cả", null, 0);
        AddTab(w, "Nguyên liệu", ItemType.Material, 1);
        AddTab(w, "Tiêu hao", ItemType.Consumable, 2);
        currentTab = tabs[0];

        // Luoi o do
        int rows = Mathf.CeilToInt(InventoryManager.Instance.Capacity / (float)Columns);
        float gridWidth = Columns * SlotSize + (Columns - 1) * SlotGap + 40f;
        float gridHeight = rows * SlotSize + (rows - 1) * SlotGap + 40f;

        var gridPanel = CreateImage("Grid", w, null, PanelColor);
        PlaceTopLeft(gridPanel.rectTransform, new Vector2(52f, -176f), new Vector2(gridWidth, gridHeight));

        var layout = gridPanel.gameObject.AddComponent<GridLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 20, 20);
        layout.cellSize = new Vector2(SlotSize, SlotSize);
        layout.spacing = new Vector2(SlotGap, SlotGap);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Columns;

        for (int i = 0; i < rows * Columns; i++)
            slotViews.Add(CreateSlot(gridPanel.transform, i));

        emptyText = CreateText("Empty", w, 28, MutedText, TextAnchor.MiddleCenter);
        emptyText.text = "Túi đồ đang trống";
        PlaceTopLeft(emptyText.rectTransform, new Vector2(52f, -176f), new Vector2(gridWidth, gridHeight));

        // O chi tiet ben phai
        var detailPanel = CreateImage("Detail", w, null, PanelColor);
        PlaceTopLeft(detailPanel.rectTransform, new Vector2(52f + gridWidth + 28f, -176f),
            new Vector2(1200f - 52f * 2f - gridWidth - 28f, gridHeight));
        BuildDetail(detailPanel.transform);

        // Goi y phim
        var footer = CreateText("Footer", w, 24, MutedText, TextAnchor.MiddleCenter);
        footer.text = "<color=" + GuideHUD.KeyColor + ">[I]</color> / <color=" + GuideHUD.KeyColor +
                      ">[Esc]</color> Đóng túi đồ     <color=" + GuideHUD.KeyColor +
                      ">Chuột trái</color> Chọn vật phẩm";
        Place(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1000f, 40f));
    }

    private void AddTab(Transform parent, string label, ItemType? filter, int index)
    {
        var background = CreateImage("Tab_" + label, parent, null, PanelColor);
        background.raycastTarget = true;
        PlaceTopLeft(background.rectTransform, new Vector2(52f + index * 182f, -110f), new Vector2(170f, 48f));

        var text = CreateText("Label", background.transform, 24, Color.white, TextAnchor.MiddleCenter);
        text.fontStyle = FontStyle.Bold;
        text.text = label;
        Stretch(text.rectTransform);

        var tab = new TabView { label = label, filter = filter, background = background, text = text };
        tabs.Add(tab);

        var button = background.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(() => SelectTab(tab));
    }

    private SlotView CreateSlot(Transform parent, int index)
    {
        // Goc trong suot de nhan chuot; glow ve truoc plaque nen nam phia sau
        var hit = CreateImage("Slot_" + index, parent, null, new Color(1f, 1f, 1f, 0f));
        hit.raycastTarget = true;

        var glow = CreateImage("Glow", hit.transform, TetUISprites.Glow, Color.white);
        glow.type = Image.Type.Sliced;
        Stretch(glow.rectTransform, -TetUISprites.GlowSpread * 0.6f);

        var plaque = CreateImage("Plaque", hit.transform, TetUISprites.Plaque, SlotEmptyColor);
        plaque.type = Image.Type.Sliced;
        Stretch(plaque.rectTransform);

        var icon = CreateImage("Icon", hit.transform, null, Color.white);
        icon.preserveAspect = true;
        Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(60f, 60f));

        var letter = CreateText("Letter", icon.transform, 30, Gold, TextAnchor.MiddleCenter);
        letter.fontStyle = FontStyle.Bold;
        Stretch(letter.rectTransform);

        var count = CreateText("Count", hit.transform, 22, Color.white, TextAnchor.LowerRight);
        count.fontStyle = FontStyle.Bold;
        Stretch(count.rectTransform, -12f);

        var view = new SlotView { glow = glow, plaque = plaque, icon = icon, letter = letter, count = count };

        view.button = hit.gameObject.AddComponent<Button>();
        view.button.transition = Selectable.Transition.None;
        view.button.onClick.AddListener(() => SelectSlot(view));

        glow.enabled = false;
        return view;
    }

    private void BuildDetail(Transform parent)
    {
        detailRoot = new GameObject("Content", typeof(RectTransform));
        detailRoot.transform.SetParent(parent, false);
        Stretch((RectTransform)detailRoot.transform);
        var d = detailRoot.transform;

        detailIcon = CreateImage("Icon", d, null, Color.white);
        detailIcon.preserveAspect = true;
        Place(detailIcon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(130f, 130f));

        detailLetter = CreateText("Letter", detailIcon.transform, 64, Gold, TextAnchor.MiddleCenter);
        detailLetter.fontStyle = FontStyle.Bold;
        Stretch(detailLetter.rectTransform);

        detailName = CreateText("Name", d, 34, Gold, TextAnchor.MiddleCenter);
        detailName.fontStyle = FontStyle.Bold;
        PlaceTopStretch(detailName.rectTransform, -172f, 46f, 24f);

        detailType = CreateText("Type", d, 22, MutedText, TextAnchor.MiddleCenter);
        detailType.fontStyle = FontStyle.Italic;
        PlaceTopStretch(detailType.rectTransform, -218f, 30f, 24f);

        detailDescription = CreateText("Description", d, 24, Color.white, TextAnchor.UpperCenter);
        PlaceTopStretch(detailDescription.rectTransform, -262f, 120f, 32f);

        // Nut Su dung
        var buttonImage = CreateImage("UseButton", d, TetUISprites.Plaque, Color.white);
        buttonImage.type = Image.Type.Sliced;
        buttonImage.raycastTarget = true;
        Place(buttonImage.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(240f, 64f));

        var buttonText = CreateText("Label", buttonImage.transform, 26, Gold, TextAnchor.MiddleCenter);
        buttonText.fontStyle = FontStyle.Bold;
        buttonText.text = "Sử dụng";
        useButtonLabel = buttonText;
        Stretch(buttonText.rectTransform);

        useButton = buttonImage.gameObject.AddComponent<Button>();
        useButton.targetGraphic = buttonImage;
        var colors = useButton.colors;
        colors.normalColor = new Color(0.85f, 0.80f, 0.80f, 1f);
        colors.highlightedColor = Color.white;
        colors.pressedColor = new Color(0.7f, 0.6f, 0.6f, 1f);
        useButton.colors = colors;
        useButton.onClick.AddListener(UseSelected);
    }

    private void BuildToast(Transform root)
    {
        var panel = CreateImage("Toast", root, null, PanelColor);
        Place(panel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 320f), new Vector2(440f, 68f));

        toastGroup = panel.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;

        toastIcon = CreateImage("Icon", panel.transform, null, Color.white);
        toastIcon.preserveAspect = true;
        Place(toastIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(44f, 44f));
        toastIcon.rectTransform.pivot = new Vector2(0f, 0.5f);

        toastLetter = CreateText("Letter", toastIcon.transform, 22, Gold, TextAnchor.MiddleCenter);
        toastLetter.fontStyle = FontStyle.Bold;
        Stretch(toastLetter.rectTransform);

        toastText = CreateText("Text", panel.transform, 25, Color.white, TextAnchor.MiddleLeft);
        Stretch(toastText.rectTransform);
        toastText.rectTransform.offsetMin = new Vector2(74f, 0f);
        toastText.rectTransform.offsetMax = new Vector2(-16f, 0f);
    }

    // ------------------------------------------------------------------ helper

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

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    /// <summary>Dat theo goc tren-trai cua cha (toa do y am = di xuong).</summary>
    private static void PlaceTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        Place(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size);
    }

    /// <summary>Keo ngang het cha (tru le hai ben), bam mep tren.</summary>
    private static void PlaceTopStretch(RectTransform rect, float top, float height, float margin)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(margin, top - height);
        rect.offsetMax = new Vector2(-margin, top);
    }

    /// <summary>Phu kin cha. inset am = tran ra ngoai.</summary>
    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }
}
