using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class FlowerMarketEditModeTests
{
    QuestManager quests;
    InventoryManager inventory;
    VillageTrustManager trust;
    GameSession session;
    ShopData shop;
    QuestSaveData oldQuests;
    InventorySaveData oldInventory;
    VillageTrustSaveData oldTrust;
    object oldMarket;
    int oldCoins, oldHealth, oldCapacity;
    bool ownsSession;
    List<SaveFileWrite> committed;
    string message;
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static FieldInfo MarketData => typeof(MarketProtectionEvent).GetField("data", BindingFlags.Static | BindingFlags.NonPublic);

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance; inventory = InventoryManager.Instance; trust = VillageTrustManager.Instance;
        oldQuests = quests.CreateSaveData(); oldInventory = inventory.CreateSaveData(); oldTrust = trust.CreateSaveData();
        ownsSession = UnityEngine.Object.FindFirstObjectByType<GameSession>() == null;
        session = GameSession.Instance; oldCoins = session.Coins; oldHealth = session.Health;
        if (ownsSession) session.gameObject.hideFlags = HideFlags.HideAndDontSave;
        oldMarket = MarketData.GetValue(null);
        MarketData.SetValue(null, new MarketProtectionSaveData()); // Never read/write the real market save.
        oldCapacity = inventory.Capacity;
        quests.ResetAll(); inventory.Clear(); trust.LoadSaveData(new VillageTrustSaveData { value = 50 }, false);
        trust.HookQuests();
        SetSession("Coins", 100); SetSession("Health", 100);
        shop = Resources.Load<ShopData>("Shops/Shop_Flower");
        quests.StartQuest("cho_hoa");
        committed = null;
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll();
        typeof(InventoryManager).GetField("capacity", Private).SetValue(inventory, oldCapacity);
        inventory.LoadSaveData(oldInventory); quests.LoadSaveData(oldQuests); trust.LoadSaveData(oldTrust, false);
        MarketData.SetValue(null, oldMarket);
        SetSession("Coins", oldCoins); SetSession("Health", oldHealth);
        typeof(GameSession).GetField("dirty", Private).SetValue(session, false);
        if (ownsSession) UnityEngine.Object.DestroyImmediate(session.gameObject);
    }

    void SetSession(string property, int value) => typeof(GameSession).GetProperty(property).SetValue(session, value);
    void Ready() { quests.Report(ObjectiveType.Reach, "cho_tet"); quests.Report(ObjectiveType.Talk, "nguoi_ban_hoa"); }
    bool Buy(int index, int quantity = 1, bool accept = true, ShopData from = null, bool buying = true)
    {
        Func<SaveFileWrite[], bool> persist = writes => { if (accept) committed = writes.ToList(); return accept; };
        var args = new object[] { from != null ? from : shop, index, quantity, buying, persist, null };
        bool success = (bool)typeof(ShopManager).GetMethod("TryTradeWithPersistence", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, args);
        message = (string)args[5];
        return success;
    }
    T Snapshot<T>(string key) => JsonUtility.FromJson<T>(committed.Single(w => w.key == key).json);

    [TestCase(0, 15, 5, "canh_dao")]
    [TestCase(1, 25, 10, "canh_dao_dep")]
    public void SuccessfulPurchaseCommitsCoinsItemQuestAndTotalTrust(int index, int cost, int reward, string itemId)
    {
        Ready(); Assert.That(Buy(index), Is.True);
        Assert.That(session.Coins, Is.EqualTo(100 - cost));
        Assert.That(inventory.Count(itemId), Is.EqualTo(1));
        Assert.That(quests.IsCompleted("cho_hoa"), Is.True);
        Assert.That(trust.Value, Is.EqualTo(50 + reward), "Must not also award the old +5.");
        Assert.That(message, Does.Contain("+" + reward));
        Assert.That(committed.Select(w => w.key), Is.EquivalentTo(new[] { "inventory", "session", "market_protection", "quests", "trust" }));
        Assert.That(Snapshot<SessionSaveData>("session").coins, Is.EqualTo(100 - cost));
        Assert.That(Snapshot<VillageTrustSaveData>("trust").value, Is.EqualTo(50 + reward));
        Assert.That(Snapshot<QuestSaveData>("quests").quests.Single(q => q.id == "cho_hoa").state, Is.EqualTo(QuestState.Completed));
    }

    [Test]
    public void InventoryOwnershipAndTalkingCannotFinishPurchaseObjective()
    {
        inventory.Add("canh_dao", 2); inventory.Add("canh_dao_dep", 1); Ready();
        Assert.That(quests.IsActive("cho_hoa"), Is.True);
        Assert.That(quests.Get("cho_hoa").GetProgress(2), Is.Zero);
        Assert.That(quests.Report(ObjectiveType.Custom, QuestManager.FlowerPurchaseTarget), Is.False);
        Assert.That(quests.CompleteQuest("cho_hoa"), Is.False);
        Assert.That(trust.Value, Is.EqualTo(50));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void PurchaseBeforeAllPrerequisitesIsStillAnOrdinaryTrade(bool reachedMarket)
    {
        if (reachedMarket) quests.Report(ObjectiveType.Reach, "cho_tet");
        Assert.That(Buy(1), Is.True);
        Assert.That(quests.IsActive("cho_hoa"), Is.True);
        Assert.That(trust.Value, Is.EqualTo(50));
        Ready(); Assert.That(quests.IsActive("cho_hoa"), Is.True);
        Assert.That(Buy(0), Is.True); Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void InsufficientFundsExplainHowToEarnCoinsWithoutChangingAnything()
    {
        Ready(); SetSession("Coins", 14);
        Assert.That(Buy(0), Is.False);
        Assert.That(message, Does.Contain("bán nguyên liệu"));
        Assert.That(session.Coins, Is.EqualTo(14)); Assert.That(inventory.Count("canh_dao"), Is.Zero);
        Assert.That(quests.IsActive("cho_hoa"), Is.True); Assert.That(trust.Value, Is.EqualTo(50)); Assert.That(committed, Is.Null);
    }

    [Test]
    public void RejectedSaveRollsBackTradeQuestTrustAndDiscount()
    {
        Ready(); var market = new MarketProtectionSaveData { discountAvailable = true, victimShopId = shop.shopId };
        MarketData.SetValue(null, market);
        string before = JsonUtility.ToJson(inventory.CreateSaveData());
        Assert.That(Buy(1, accept: false), Is.False);
        Assert.That(JsonUtility.ToJson(inventory.CreateSaveData()), Is.EqualTo(before));
        Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(quests.IsActive("cho_hoa"), Is.True); Assert.That(market.discountAvailable, Is.True);
        Assert.That(Buy(1), Is.True); Assert.That(session.Coins, Is.EqualTo(78));
    }

    [Test]
    public void FullInventoryCannotCompleteQuestOrChargeCoins()
    {
        Ready(); typeof(InventoryManager).GetField("capacity", Private).SetValue(inventory, 1);
        inventory.Add("canh_dao", 1);
        Assert.That(Buy(1), Is.False); Assert.That(message, Does.Contain("không đủ chỗ"));
        Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(quests.IsActive("cho_hoa"), Is.True);
    }

    [Test]
    public void BuyingMoreAfterCompletionNeverAwardsTrustAgain()
    {
        Ready(); Buy(0); Assert.That(Buy(1, 2), Is.True);
        Assert.That(inventory.Count("canh_dao"), Is.EqualTo(1)); Assert.That(inventory.Count("canh_dao_dep"), Is.EqualTo(2));
        Assert.That(session.Coins, Is.EqualTo(35)); Assert.That(trust.Value, Is.EqualTo(55));
        Assert.That(committed.Any(w => w.key == "trust"), Is.False);
    }

    [Test]
    public void BuyingMultiplePremiumBranchesAwardsTenOnlyOnce()
    {
        Ready(); Assert.That(Buy(1, 3), Is.True);
        Assert.That(session.Coins, Is.EqualTo(25)); Assert.That(inventory.Count("canh_dao_dep"), Is.EqualTo(3));
        Assert.That(trust.Value, Is.EqualTo(60));
    }

    [Test]
    public void DiscountRetainsExistingRoundingAndExpiresAfterOneSuccessfulTrade()
    {
        Ready(); MarketData.SetValue(null, new MarketProtectionSaveData { discountAvailable = true, victimShopId = shop.shopId });
        Assert.That(MarketProtectionEvent.GetBuyPrice(shop, 15), Is.EqualTo(13));
        Assert.That(MarketProtectionEvent.GetBuyPrice(shop, 25), Is.EqualTo(22));
        Assert.That(Buy(0), Is.True); Assert.That(session.Coins, Is.EqualTo(87));
        Assert.That(Snapshot<MarketProtectionSaveData>("market_protection").discountAvailable, Is.False);
        Assert.That(MarketProtectionEvent.GetBuyPrice(shop, 25), Is.EqualTo(25));
        Assert.That(Buy(1), Is.True); Assert.That(session.Coins, Is.EqualTo(62)); Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void JsonRoundTripRestoresBothQualitiesCoinsCompletionAndTrust()
    {
        Ready(); inventory.Add("canh_dao", 4); Buy(1, 2);
        var bag = Snapshot<InventorySaveData>("inventory"); var progress = Snapshot<QuestSaveData>("quests");
        var points = Snapshot<VillageTrustSaveData>("trust"); var stats = Snapshot<SessionSaveData>("session");
        quests.ResetAll(); inventory.Clear(); inventory.LoadSaveData(bag); quests.LoadSaveData(progress);
        trust.LoadSaveData(points, false); SetSession("Coins", stats.coins);
        Assert.That(inventory.Count("canh_dao"), Is.EqualTo(4)); Assert.That(inventory.Count("canh_dao_dep"), Is.EqualTo(2));
        Assert.That(session.Coins, Is.EqualTo(50)); Assert.That(quests.IsCompleted("cho_hoa"), Is.True);
        Buy(0); Assert.That(trust.Value, Is.EqualTo(60));
    }

    [TestCase(QuestState.Active)]
    [TestCase(QuestState.Completed)]
    public void OldSavePreservesItemsAndCompletedStateWithoutReusingOldCollectProgress(QuestState state)
    {
        inventory.Add("canh_dao", 3);
        var data = new QuestSaveData(); data.quests.Add(new SavedQuest { id = "cho_hoa", state = state, currentIndex = 3, progress = new[] { 1, 1, 1 } });
        quests.LoadSaveData(data);
        Assert.That(inventory.Count("canh_dao"), Is.EqualTo(3));
        Assert.That(quests.Get("cho_hoa").GetProgress(2), Is.Zero);
        Assert.That(quests.GetState("cho_hoa"), Is.EqualTo(state));
        Assert.That(Buy(1), Is.True); Assert.That(trust.Value, Is.EqualTo(state == QuestState.Active ? 60 : 50));
    }

    [Test]
    public void FoodShopAndSellingKeepOrdinaryTradeBehaviour()
    {
        Ready(); var food = Resources.Load<ShopData>("Shops/Shop_Food");
        int index = food.items.FindIndex(e => !e.sellOnly && e.canSell && e.sellPrice > 0 && e.item.type != ItemType.Quest);
        Assert.That(index, Is.GreaterThanOrEqualTo(0));
        var entry = food.items[index];
        Assert.That(Buy(index, from: food), Is.True); Assert.That(inventory.Count(entry.item.id), Is.EqualTo(1));
        Assert.That(Buy(index, from: food, buying: false), Is.True);
        Assert.That(inventory.Count(entry.item.id), Is.Zero); Assert.That(session.Coins, Is.EqualTo(100 - entry.buyPrice + entry.sellPrice));
        Assert.That(trust.Value, Is.EqualTo(50)); Assert.That(quests.IsActive("cho_hoa"), Is.True);
    }

    [Test]
    public void DongLeafCannotBeBoughtAndOnlySurplusCanBeSold()
    {
        Ready();
        IngredientPreparationState.ResetForNewGame();
        BanhChungPrepTracker.StepOverrideForTests = () => 0;
        try
        {
            var food = Resources.Load<ShopData>("Shops/Shop_Food");
            int leafIndex = food.items.FindIndex(e => e.item != null && e.item.id == "dong_leaf");
            Assert.That(leafIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(food.items[leafIndex].sellOnly, Is.True);
            Assert.That(Buy(leafIndex, from: food), Is.False);
            Assert.That(inventory.Count("dong_leaf"), Is.Zero);
            Assert.That(session.Coins, Is.EqualTo(100));

            inventory.Add("dong_leaf", 12);
            Assert.That(BanhChungPrepTracker.SellableDongLeaves(), Is.EqualTo(2));
            Assert.That(Buy(leafIndex, 3, from: food, buying: false), Is.False);
            Assert.That(session.Coins, Is.EqualTo(100));
            Assert.That(inventory.Count("dong_leaf"), Is.EqualTo(12));

            Assert.That(Buy(leafIndex, 2, from: food, buying: false), Is.True);
            Assert.That(inventory.Count("dong_leaf"), Is.EqualTo(10));
            Assert.That(session.Coins, Is.EqualTo(100 + 2 * food.items[leafIndex].sellPrice));
            Assert.That(Snapshot<InventorySaveData>("inventory").items.Single(i => i.id == "dong_leaf").count, Is.EqualTo(10));
            Assert.That(Snapshot<SessionSaveData>("session").coins, Is.EqualTo(session.Coins));
        }
        finally
        {
            BanhChungPrepTracker.StepOverrideForTests = null;
            IngredientPreparationState.ResetForNewGame();
        }
    }

    [TestCase(0)]
    [TestCase(100)]
    public void InvalidQuantitiesCannotTrade(int amount)
    {
        Ready(); Assert.That(Buy(0, amount), Is.False); Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(committed, Is.Null);
    }

    [Test]
    public void BuyingWithoutAnActiveQuestDoesNotCreateOrRewardAQuest()
    {
        quests.ResetAll();
        Assert.That(Buy(1), Is.True); Assert.That(quests.Get("cho_hoa"), Is.Null);
        Assert.That(inventory.Count("canh_dao_dep"), Is.EqualTo(1)); Assert.That(trust.Value, Is.EqualTo(50));
    }

    [Test]
    public void SameItemBoughtAtAnotherShopDoesNotFinishFlowerQuest()
    {
        Ready(); var other = UnityEngine.Object.Instantiate(shop); other.shopId = "test_other_flower_shop";
        try
        {
            Assert.That(Buy(0, from: other), Is.True); Assert.That(quests.IsActive("cho_hoa"), Is.True);
            Assert.That(trust.Value, Is.EqualTo(50));
        }
        finally { UnityEngine.Object.DestroyImmediate(other); }
    }

    [Test]
    public void DeadPlayerCannotTradeOrReceiveQuestReward()
    {
        Ready(); SetSession("Health", 0);
        Assert.That(Buy(1), Is.False); Assert.That(committed, Is.Null);
        Assert.That(session.Coins, Is.EqualTo(100)); Assert.That(trust.Value, Is.EqualTo(50));
    }
}
