using NUnit.Framework;

/// <summary>
/// Tien du de goi banh: mua nguyen lieu (gao nep, dau xanh, thit ba chi - moi loai 10) o cho ngay 29
/// ke ca khi nguoi choi chua xin chu ong do. Doi gia / tien thuong ma lam hong dieu nay thi test do.
/// </summary>
public class EconomyEditModeTests
{
    private const int StartingCoins = 100;   // GameProgress.StartNewGame
    private const int PortionsEach = 10;     // Quest_02_NoiBanh: mua_nguyen_lieu 30

    private static int Price(string itemId) => ItemDatabase.Get(itemId).price;
    private static int Reward(string questId) => QuestDatabase.Get(questId).coinReward;

    private static int IngredientCost() =>
        (Price("gao_nep") + Price("dau_xanh") + Price("thit_ba_chi")) * PortionsEach;

    [Test]
    public void IngredientsCost240()
    {
        Assert.That(Price("gao_nep"), Is.EqualTo(7));
        Assert.That(Price("dau_xanh"), Is.EqualTo(7));
        Assert.That(Price("thit_ba_chi"), Is.EqualTo(10));
        Assert.That(IngredientCost(), Is.EqualTo(240));
    }

    [Test]
    public void CanBuyIngredientsBeforeVisitingTheCalligrapher()
    {
        // Ngay 28: don nha + duoi chuot + nhiem vu phu qua dua; ngay 29 mua canh dao truoc
        int coins = StartingCoins + Reward("don_mai_nha") + Reward("duoi_chuot") + Reward("dua_hau_bac_sau")
                    - Price("canh_dao");
        Assert.That(coins, Is.GreaterThanOrEqualTo(IngredientCost()),
            "Chua xin chu ong do van phai du tien mua nguyen lieu");
    }

    [Test]
    public void MainPathLeavesMoneyForSpoiledCakes()
    {
        int coins = StartingCoins + Reward("don_mai_nha") + Reward("duoi_chuot") + Reward("net_chu")
                    - Price("canh_dao") - IngredientCost();
        Assert.That(coins, Is.GreaterThanOrEqualTo(50), "Con tien mua lai nguyen lieu khi chuot pha banh");
    }
}
