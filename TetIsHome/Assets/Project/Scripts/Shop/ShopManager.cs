
using System;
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
        return TryTradeWithPersistence(shop, itemIndex, quantity, isBuying, SaveSystem.SaveBatch, out message);
    }

    // Isolated EditMode tests can exercise failed commits without touching the player's saves.
    internal static bool TryTradeWithPersistence(ShopData shop, int itemIndex, int quantity, bool isBuying,
        Func<SaveFileWrite[], bool> persist, out string message)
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

        if (isBuying && entry.sellOnly)
        {
            message = "Vật phẩm này chỉ có thể lấy trong rừng.";
            return false;
        }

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
                message = QuestManager.IsFlowerProduct(shop, item)
                    ? "Chưa đủ xu, hãy bán nguyên liệu để kiếm thêm."
                    : "Bạn không có đủ xu.";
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

            if (item.id == "dong_leaf" && quantity > BanhChungPrepTracker.SellableDongLeaves())
            {
                message = "Cần giữ đủ lá dong để gói 5 bánh chưng; chỉ bán được lá dư.";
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
            var flowerCompletion = isBuying && QuestManager.IsFlowerProduct(shop, item)
                ? QuestManager.Instance.PrepareFlowerPurchase(shop, item) : null;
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

                    var writes = new List<SaveFileWrite>
                    {
                        SaveFileWrite.Create(
                            InventoryManager.SaveKey,
                            inventoryData),

                        SaveFileWrite.Create(
                            GameSession.SaveKey,
                            sessionData),
                        SaveFileWrite.Create(
                            MarketProtectionEvent.SaveKey,
                            MarketProtectionEvent.DataAfterTrade(shop, isBuying))
                    };
                    if (flowerCompletion != null) writes.AddRange(flowerCompletion.Writes);
                    return persist(writes.ToArray());
                },

                () =>
                {
                    flowerCompletion?.ApplyCommitted();
                    session.AddCoins(coinChange);
                }
            );

            if (!success)
            {
                message = "Giao dịch thất bại. Vui lòng thử lại.";
                return false;
            }

            if (isBuying)
                MarketProtectionEvent.ApplySuccessfulPurchase(shop);

            flowerCompletion?.Publish();

            message = isBuying
                ? $"Đã mua {quantity} {item.DisplayName} (-{total} xu)"
                : $"Đã bán {quantity} {item.DisplayName} (+{total} xu)";
            if (flowerCompletion != null)
                message = $"Đã mua {quantity} {item.DisplayName}. Niềm Tin +{flowerCompletion.TrustReward}.";

            return true;
        }
        finally
        {
            isTrading = false;
        }
    }
}
