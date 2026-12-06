
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopItemSlotUI : MonoBehaviour
{
    [Header("Thanh phan giao dien")]
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text itemPriceText;
    [SerializeField] private Button selectButton;
    [SerializeField] private Image backgroundImage;

    [Header("Mau trang thai")]
    [SerializeField]
    private Color normalColor =
        new Color32(249, 239, 218, 255);

    [SerializeField]
    private Color selectedColor =
        new Color32(232, 201, 143, 255);

    private Action onSelected;

    private void Awake()
    {
        if (selectButton == null)
            selectButton = GetComponent<Button>();

        if (backgroundImage == null)
            backgroundImage = GetComponent<Image>();

        if (selectButton != null)
            selectButton.onClick.AddListener(HandleClick);
    }

    public void Setup(
        Sprite icon,
        string itemName,
        int price,
        Action callback)
    {
        if (itemIcon != null)
        {
            itemIcon.sprite = icon;
            itemIcon.enabled = icon != null;
        }

        if (itemNameText != null)
            itemNameText.text = itemName;

        if (itemPriceText != null)
            itemPriceText.text = price + " xu";

        onSelected = callback;

        SetSelected(false);
    }

    private void HandleClick()
    {
        onSelected?.Invoke();
    }

    public void SetSelected(bool selected)
    {
        if (backgroundImage != null)
        {
            backgroundImage.color =
                selected ? selectedColor : normalColor;
        }
    }

    private void OnDestroy()
    {
        if (selectButton != null)
            selectButton.onClick.RemoveListener(HandleClick);
    }
}
