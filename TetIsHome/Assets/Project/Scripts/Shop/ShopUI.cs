
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class ShopUI : MonoBehaviour
{
    [Header("Cua so Shop")]
    [SerializeField] private GameObject shopOverlay;
    [SerializeField] private TMP_Text shopTitleText;
    [SerializeField] private TMP_Text greetingText;
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private Button closeButton;

    [Header("Tab mua ban")]
    [SerializeField] private Button buyTabButton;
    [SerializeField] private Button sellTabButton;

    [Header("Danh sach vat pham")]
    [SerializeField] private Transform itemContent;
    [SerializeField] private ShopItemSlotUI itemSlotPrefab;

    [Header("Chi tiet vat pham")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private TMP_Text detailNameText;
    [SerializeField] private TMP_Text detailDescriptionText;
    [SerializeField] private TMP_Text ownedText;
    [SerializeField] private TMP_Text unitPriceText;

    [Header("So luong va giao dich")]
    [SerializeField] private Button minusButton;
    [SerializeField] private Button plusButton;
    [SerializeField] private TMP_Text quantityText;
    [SerializeField] private TMP_Text totalPriceText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private TMP_Text confirmButtonText;
    [SerializeField] private TMP_Text messageText;

    [Header("Mau giao dien")]
    [SerializeField]
    private Color activeTabColor =
        new Color32(138, 40, 28, 255);

    [SerializeField]
    private Color inactiveTabColor =
        new Color32(228, 208, 167, 255);

    private readonly Dictionary<int, ShopItemSlotUI> slots =
        new Dictionary<int, ShopItemSlotUI>();

    private ShopData currentShop;
    private int selectedIndex = -1;
    private int quantity = 1;
    private bool isBuying = true;
    private bool isOpen;

    private float previousTimeScale;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    private PlayerMovement playerMovement;
    private bool previousMovementLocked;

    private void Awake()
    {
        shopOverlay.SetActive(false);

        closeButton.onClick.AddListener(Close);
        buyTabButton.onClick.AddListener(ShowBuyTab);
        sellTabButton.onClick.AddListener(ShowSellTab);
        minusButton.onClick.AddListener(DecreaseQuantity);
        plusButton.onClick.AddListener(IncreaseQuantity);
        confirmButton.onClick.AddListener(ConfirmTrade);
    }

    private void OnEnable()
    {
        ShopNPC.ShopRequested += Open;
    }

    private void OnDisable()
    {
        ShopNPC.ShopRequested -= Open;
        Close();
    }

    private void Update()
    {
        if (!isOpen)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    // ================= MO / DONG SHOP =================

    public void Open(ShopData shop)
    {
        if (shop == null || isOpen ||
            MarketProtectionEvent.IsShopBlocked(shop) ||
            UIState.BlocksGameplayInput ||
            Time.timeScale <= 0f ||
            GameSession.Instance.Health <= 0)
            return;

        currentShop = shop;
        isBuying = true;
        isOpen = true;
        quantity = 1;
        selectedIndex = -1;

        UIState.OpenMenu();

        previousTimeScale = Time.timeScale;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        playerMovement =
            FindFirstObjectByType<PlayerMovement>();

        if (playerMovement != null)
        {
            previousMovementLocked =
                playerMovement.IsMovementLocked;

            playerMovement.SetMovementLocked(true);
        }

        Time.timeScale = 0f;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        shopOverlay.SetActive(true);

        shopTitleText.text =
            currentShop.shopName.ToUpperInvariant();

        greetingText.text = currentShop.greeting;
        messageText.text = "";

        RefreshCoins();
        RefreshTabs();
        BuildItemList(-1);
    }

    public void Close()
    {
        if (!isOpen)
            return;

        isOpen = false;

        if (shopOverlay != null)
            shopOverlay.SetActive(false);

        Time.timeScale = previousTimeScale;

        if (playerMovement != null)
        {
            playerMovement.SetMovementLocked(
                previousMovementLocked);
        }

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        UIState.CloseMenu();

        currentShop = null;
        selectedIndex = -1;
    }

    // ================= TAB MUA / BAN =================

    private void ShowBuyTab()
    {
        if (!isOpen || isBuying)
            return;

        isBuying = true;
        RefreshTabs();
        BuildItemList();
    }

    private void ShowSellTab()
    {
        if (!isOpen || !isBuying || !SupportsSelling())
            return;

        isBuying = false;
        RefreshTabs();
        BuildItemList();
    }

    private bool SupportsSelling()
    {
        if (currentShop == null || currentShop.items == null)
            return false;

        foreach (ShopItem entry in currentShop.items)
        {
            if (entry != null && entry.item != null &&
                !string.IsNullOrEmpty(entry.item.id) && entry.canSell &&
                entry.item.type != ItemType.Quest && entry.sellPrice > 0)
                return true;
        }

        return false;
    }

    private void RefreshTabs()
    {
        // Re-evaluate ShopData on every open/tab refresh, regardless of inventory.
        sellTabButton.gameObject.SetActive(SupportsSelling());

        buyTabButton.image.color =
            isBuying ? activeTabColor : inactiveTabColor;

        sellTabButton.image.color =
            isBuying ? inactiveTabColor : activeTabColor;

        Color activeText = new Color32(255, 226, 161, 255);
        Color inactiveText = new Color32(113, 80, 51, 255);

        TMP_Text buyText =
            buyTabButton.GetComponentInChildren<TMP_Text>();

        TMP_Text sellText =
            sellTabButton.GetComponentInChildren<TMP_Text>();

        if (buyText != null)
            buyText.color = isBuying ? activeText : inactiveText;

        if (sellText != null)
            sellText.color = isBuying ? inactiveText : activeText;

        confirmButtonText.text =
            isBuying ? "XÁC NHẬN MUA" : "XÁC NHẬN BÁN";
    }

    // ================= DANH SACH VAT PHAM =================

    private void BuildItemList(int preferredIndex = -1)
    {
        foreach (var slot in slots.Values)
        {
            if (slot != null)
            {
                slot.gameObject.SetActive(false);
                Destroy(slot.gameObject);
            }
        }

        slots.Clear();

        selectedIndex = -1;
        quantity = 1;
        messageText.text = "";

        int firstIndex = -1;

        if (currentShop != null &&
            currentShop.items != null)
        {
            for (int i = 0; i < currentShop.items.Count; i++)
            {
                var entry = currentShop.items[i];

                if (ReferenceEquals(entry, null) ||
                    entry.item == null)
                    continue;

                if (isBuying && entry.sellOnly)
                    continue;

                if (!isBuying)
                {
                    if (!entry.canSell)
                        continue;

                    if (InventoryManager.Instance.Count(
                            entry.item.id) <= 0)
                        continue;
                }

                int index = i;

                int price = isBuying
                    ? MarketProtectionEvent.GetBuyPrice(currentShop, entry.buyPrice)
                    : entry.sellPrice;

                ShopItemSlotUI slot =
                    Instantiate(itemSlotPrefab, itemContent);

                slot.gameObject.SetActive(true);

                slot.Setup(
                    entry.item.icon,
                    entry.item.DisplayName,
                    price,
                    () => SelectItem(index));

                slots.Add(index, slot);

                if (firstIndex == -1)
                    firstIndex = index;
            }
        }

        if (slots.ContainsKey(preferredIndex))
        {
            SelectItem(preferredIndex);
        }
        else if (firstIndex >= 0)
        {
            SelectItem(firstIndex);
        }
        else
        {
            ClearDetail();
        }
    }

    // ================= CHON VAT PHAM =================

    private void SelectItem(int index)
    {
        if (!slots.ContainsKey(index))
            return;

        selectedIndex = index;
        quantity = 1;
        messageText.text = "";

        foreach (var pair in slots)
        {
            pair.Value.SetSelected(
                pair.Key == selectedIndex);
        }

        RefreshDetail();
    }

    private bool HasSelection()
    {
        return currentShop != null &&
               currentShop.items != null &&
               selectedIndex >= 0 &&
               selectedIndex < currentShop.items.Count;
    }

    private void RefreshDetail()
    {
        if (!HasSelection())
        {
            ClearDetail();
            return;
        }

        var entry = currentShop.items[selectedIndex];
        ItemData item = entry.item;

        int owned = InventoryManager.Instance.Count(item.id);

        int sellable = !isBuying && item.id == "dong_leaf"
            ? BanhChungPrepTracker.SellableDongLeaves() : owned;

        int price = isBuying
            ? MarketProtectionEvent.GetBuyPrice(currentShop, entry.buyPrice)
            : entry.sellPrice;

        int maxQuantity = isBuying
            ? 99
            : Mathf.Min(99, sellable);

        quantity = Mathf.Clamp(
            quantity, 1, Mathf.Max(1, maxQuantity));

        detailIcon.sprite = item.icon;
        detailIcon.enabled = item.icon != null;

        detailNameText.text = item.DisplayName;
        detailDescriptionText.text = !isBuying && item.id == "dong_leaf" && sellable == 0
            ? item.description + "\nCần giữ đủ lá để gói 5 bánh chưng. Hãy hái thêm lá trong rừng."
            : item.description;

        ownedText.text = owned.ToString();
        unitPriceText.text = price + " xu";
        quantityText.text = quantity.ToString();

        totalPriceText.text =
            ((long)price * quantity) + " xu";

        minusButton.interactable = quantity > 1;
        plusButton.interactable = quantity < maxQuantity;

        confirmButton.interactable =
            isBuying || (entry.canSell && sellable >= quantity);

        RefreshCoins();
    }

    private void ClearDetail()
    {
        detailIcon.sprite = null;
        detailIcon.enabled = false;

        detailNameText.text = isBuying
            ? "Không có mặt hàng"
            : "Không có vật phẩm để bán";

        detailDescriptionText.text = "";

        ownedText.text = "0";
        unitPriceText.text = "0 xu";
        quantityText.text = "0";
        totalPriceText.text = "0 xu";

        minusButton.interactable = false;
        plusButton.interactable = false;
        confirmButton.interactable = false;
    }

    // ================= SO LUONG =================

    private void IncreaseQuantity()
    {
        if (!HasSelection())
            return;

        var entry = currentShop.items[selectedIndex];

        int maxQuantity = isBuying
            ? 99
            : Mathf.Min(
                99,
                entry.item.id == "dong_leaf"
                    ? BanhChungPrepTracker.SellableDongLeaves()
                    : InventoryManager.Instance.Count(entry.item.id));

        if (quantity < maxQuantity)
            quantity++;

        messageText.text = "";
        RefreshDetail();
    }

    private void DecreaseQuantity()
    {
        if (!HasSelection())
            return;

        quantity = Mathf.Max(1, quantity - 1);

        messageText.text = "";
        RefreshDetail();
    }

    // ================= GIAO DICH =================

    private void ConfirmTrade()
    {
        if (!isOpen || !HasSelection())
            return;

        string message;
        bool success;

        if (isBuying)
        {
            success = ShopManager.TryBuy(
                currentShop,
                selectedIndex,
                quantity,
                out message);
        }
        else
        {
            success = ShopManager.TrySell(
                currentShop,
                selectedIndex,
                quantity,
                out message);
        }

        if (success)
        {
            if (isBuying)
            {
                MarketProtectionEvent.Instance?.OnPurchaseCompleted(currentShop);
            }

            // A purchase can consume the shop-wide discount. Refresh every row
            // as well as the detail panel, retaining the selected item if present.
            BuildItemList(selectedIndex);
        }
        else
        {
            RefreshDetail();
        }

        RefreshCoins();

        messageText.text = message;

        messageText.color = success
            ? new Color32(45, 110, 55, 255)
            : new Color32(165, 45, 35, 255);
    }

    private void RefreshCoins()
    {
        coinsText.text =
            GameSession.Instance.Coins + " xu";
    }
}
