
using System.Collections.Generic;

public static class ShopManager
{
    private static bool isTrading;

    // Mua vat pham
    public static bool TryBuy(
        ShopData shop,
        int itemIndex,
        int quantity,
        out string message)
    {
        return TryTrade(
            shop, itemIndex, quantity, true, out message);
    }

    // Ban vat pham
    public static bool TrySell(
        ShopData shop,
        int itemIndex,
        int quantity,
        out string message)
    {
        return TryTrade(
            shop, itemIndex, quantity, false, out message);
    }

    // Xu ly giao dich dung chung
    private static bool TryTrade(
        ShopData shop,
        int itemIndex,
        int quantity,
        bool isBuying,
        out string message)
    {
        if (isTrading)
        {
            message = "Đang xử lý giao dịch.";
            return false;
        }

        if (shop == null || shop.items == null ||
            itemIndex < 0 || itemIndex >= shop.items.Count)
        {
            message = "Mặt hàng không hợp lệ.";
            return false;
        }

        ShopItem entry = shop.items[itemIndex];

        if (entry == null || entry.item == null ||
            string.IsNullOrEmpty(entry.item.id))
        {
            message = "Không tìm thấy vật phẩm.";
            return false;
        }

        if (quantity < 1 || quantity > 99)
        {
            message = "Số lượng không hợp lệ.";
            return false;
        }

        ItemData item = entry.item;

        if (!isBuying &&
            (!entry.canSell || item.type == ItemType.Quest))
        {
            message = "Không thể bán vật phẩm này.";
            return false;
        }

        int unitPrice = isBuying
            ? MarketProtectionEvent.GetBuyPrice(shop, entry.buyPrice)
            : entry.sellPrice;

        long totalLong = (long)unitPrice * quantity;

        if (unitPrice <= 0 || totalLong > int.MaxValue)
        {
            message = "Giá vật phẩm không hợp lệ.";
            return false;
        }

        int total = (int)totalLong;

        GameSession session = GameSession.Instance;
        InventoryManager inventory = InventoryManager.Instance;

        if (session.Health <= 0)
        {
            message = "Không thể giao dịch lúc này.";
            return false;
        }

        if (isBuying)
        {
            if (session.Coins < total)
            {
                message = "Bạn không có đủ xu.";
                return false;
            }

            if (!inventory.CanAdd(item, quantity))
            {
                message = "Túi đồ không đủ chỗ.";
                return false;
            }
        }
        else
        {
            if (!inventory.Has(item.id, quantity))
            {
                message = "Bạn không có đủ vật phẩm.";
                return false;
            }

            if ((long)session.Coins + total > int.MaxValue)
            {
                message = "Số xu vượt quá giới hạn.";
                return false;
            }
        }

        int coinChange = isBuying ? -total : total;

        var costs = new List<ItemReward>();
        var rewards = new List<ItemReward>();

        var tradeItem = new ItemReward
        {
            itemId = item.id,
            amount = quantity
        };

        if (isBuying)
            rewards.Add(tradeItem);
        else
            costs.Add(tradeItem);

        isTrading = true;

        try
        {
            bool success = inventory.ExchangeAndPersist(
                costs,
                rewards,

                inventoryData =>
                {
                    var sessionData = new SessionSaveData
                    {
                        version = 1,
                        health = session.Health,
                        stamina = session.Stamina,
                        coins = session.Coins + coinChange
                    };

                    return SaveSystem.SaveBatch(
                        SaveFileWrite.Create(
                            InventoryManager.SaveKey,
                            inventoryData),

                        SaveFileWrite.Create(
                            GameSession.SaveKey,
                            sessionData),
                        SaveFileWrite.Create(
                            MarketProtectionEvent.SaveKey,
                            MarketProtectionEvent.DataAfterTrade(shop, isBuying))
                    );
                },

                () => session.AddCoins(coinChange)
            );

            if (!success)
            {
                message = "Giao dịch thất bại. Vui lòng thử lại.";
                return false;
            }

            if (isBuying)
                MarketProtectionEvent.ApplySuccessfulPurchase(shop);

            message = isBuying
                ? $"Đã mua {quantity} {item.DisplayName} (-{total} xu)"
                : $"Đã bán {quantity} {item.DisplayName} (+{total} xu)";

            return true;
        }
        finally
        {
            isTrading = false;
        }
    }
}
