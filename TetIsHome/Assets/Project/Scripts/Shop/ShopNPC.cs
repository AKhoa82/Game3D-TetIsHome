
using System;
using UnityEngine;

public class ShopNPC : Interactable
{
    [Header("Du lieu cua hang")]
    [SerializeField] private ShopData shopData;

    public ShopData Shop => shopData;

    public static event Action<ShopData> ShopRequested;

    public override string GetPrompt()
    {
        if (shopData == null)
            return "Cửa hàng chưa mở";

        return "Mua bán - " + shopData.shopName;
    }

    public override void Interact(GameObject player)
    {
        if (player == null || shopData == null)
            return;

        if (GameSession.Instance.Health <= 0)
            return;

        if (UIState.BlocksGameplayInput)
            return;

        ShopRequested?.Invoke(shopData);
    }
}
