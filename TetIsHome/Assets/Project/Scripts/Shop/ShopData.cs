
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ShopItem
{
    public ItemData item;

    [Min(1)]
    public int buyPrice = 5;

    [Tooltip("Chi nhan mua tu nguoi choi; khong hien trong danh sach ban hang.")]
    public bool sellOnly = false;

    public bool canSell = false;

    [Min(0)]
    public int sellPrice = 2;
}

[CreateAssetMenu(
    fileName = "Shop_New",
    menuName = "TetIsHome/Shop Data")]
public class ShopData : ScriptableObject
{
    [Header("Thong tin cua hang")]
    public string shopId;

    public string shopName;

    public string vendorName;

    [TextArea(2, 4)]
    public string greeting;

    [Header("Danh sach mat hang")]
    public List<ShopItem> items = new List<ShopItem>();
}
