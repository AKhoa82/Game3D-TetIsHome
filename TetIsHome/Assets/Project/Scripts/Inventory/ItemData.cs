using UnityEngine;

public enum ItemType
{
    Quest,
    Material,
    Consumable
}

/// <summary>
/// Du lieu mot loai vat pham. Tao bang: chuot phai > Create > TetIsHome > Item Data.
/// Dat file trong Assets/Project/Resources/Items de ItemDatabase tu tim thay.
/// id phai trung voi itemID cua PickupItem.
/// </summary>
[CreateAssetMenu(fileName = "Item_", menuName = "TetIsHome/Item Data")]
public class ItemData : ScriptableObject
{
    [Header("Dinh danh")]
    [Tooltip("Ma vat pham, trung voi itemID cua PickupItem. Vd: dong_leaf")]
    public string id;
    public string displayName;
    [TextArea(2, 4)] public string description;

    [Header("Hien thi")]
    [Tooltip("De trong = ve vong tron vang voi chu cai dau cua ten")]
    public Sprite icon;
    public Color iconColor = new Color(1f, 0.85f, 0.42f, 1f);

    [Header("Phan loai")]
    public ItemType type = ItemType.Material;
    [Min(1)] public int maxStack = 99;
    [Tooltip("Gia mua o Shop (xu)")]
    [Min(0)] public int price;

    [Header("Chi dung cho vat pham Tieu hao")]
    [Min(0)] public int healAmount;
    [Min(0)] public int staminaAmount;

    public bool CanUse => type == ItemType.Consumable;

    public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;

    public string TypeLabel
    {
        get
        {
            switch (type)
            {
                case ItemType.Quest: return "Vật phẩm nhiệm vụ";
                case ItemType.Consumable: return "Vật phẩm tiêu hao";
                default: return "Nguyên liệu";
            }
        }
    }
}
