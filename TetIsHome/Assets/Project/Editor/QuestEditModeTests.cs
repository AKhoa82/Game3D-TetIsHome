using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class QuestEditModeTests
{
    private readonly List<Object> created = new List<Object>();
    private QuestManager quests;
    private InventoryManager inventory;

    private ItemData Item(string id)
    {
        var item = ScriptableObject.CreateInstance<ItemData>();
        item.id = id;
        item.displayName = id;
        created.Add(item);
        return item;
    }

    private QuestData Quest(string id, bool sequential, params QuestObjective[] objectives)
    {
        var quest = ScriptableObject.CreateInstance<QuestData>();
        quest.id = id;
        quest.title = id;
        quest.sequential = sequential;
        quest.objectives = new List<QuestObjective>(objectives);
        created.Add(quest);
        QuestDatabase.Register(quest);
        return quest;
    }

    private static QuestObjective Objective(ObjectiveType type, string target, int amount = 1, bool consume = false)
    {
        return new QuestObjective { type = type, targetId = target, amount = amount, consumeItems = consume };
    }

    [SetUp]
    public void SetUp()
    {
        inventory = InventoryManager.Instance;
        inventory.Clear();
        quests = QuestManager.Instance;
        quests.ResetAll();
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll();
        inventory.Clear();
        foreach (var obj in created)
        {
            if (obj is QuestData quest)
                QuestDatabase.Unregister(quest.id);
            if (obj) Object.DestroyImmediate(obj);
        }
        created.Clear();
    }

    [Test]
    public void StartQuestMakesItActiveAndTracked()
    {
        var quest = Quest("test_start", true, Objective(ObjectiveType.Talk, "ba"));

        Assert.That(quests.StartQuest(quest), Is.True);
        Assert.That(quests.GetState("test_start"), Is.EqualTo(QuestState.Active));
        Assert.That(quests.Tracked.Quest, Is.SameAs(quest));
        Assert.That(quests.StartQuest(quest), Is.False, "Khong nhan lai quest dang lam");
    }

    [Test]
    public void CollectObjectiveFollowsInventory()
    {
        var item = Item("test_la");
        var quest = Quest("test_collect", false, Objective(ObjectiveType.Collect, "test_la", 3));
        quests.StartQuest(quest);

        inventory.Add(item, 2);
        Assert.That(quests.Get("test_collect").GetProgress(0), Is.EqualTo(2));
        Assert.That(quests.IsActive("test_collect"), Is.True);

        inventory.Add(item, 1);
        Assert.That(quests.IsCompleted("test_collect"), Is.True);
    }

    [Test]
    public void ItemsOwnedBeforeStartCount()
    {
        inventory.Add(Item("test_san"), 1);
        var quest = Quest("test_owned", true,
            Objective(ObjectiveType.Collect, "test_san"),
            Objective(ObjectiveType.Talk, "ba"));

        quests.StartQuest(quest);

        Assert.That(quests.Get("test_owned").CurrentIndex, Is.EqualTo(1));
    }

    [Test]
    public void SequentialQuestIgnoresReportsForLaterObjectives()
    {
        var quest = Quest("test_seq", true,
            Objective(ObjectiveType.Reach, "cho_tet"),
            Objective(ObjectiveType.Talk, "ong_do"));
        quests.StartQuest(quest);

        Assert.That(quests.Report(ObjectiveType.Talk, "ong_do"), Is.False);
        Assert.That(quests.Report(ObjectiveType.Reach, "CHO_TET"), Is.True, "targetId khong phan biet hoa thuong");
        Assert.That(quests.Report(ObjectiveType.Talk, "ong_do"), Is.True);
        Assert.That(quests.IsCompleted("test_seq"), Is.True);
    }

    [Test]
    public void CompleteGivesRewardsConsumesItemsAndStartsNextQuest()
    {
        var material = Item("test_nguyen_lieu");
        var reward = Item("test_banh");
        var next = Quest("test_next", true, Objective(ObjectiveType.Talk, "ba"));
        var quest = Quest("test_reward", true,
            Objective(ObjectiveType.Collect, "test_nguyen_lieu", 2, consume: true),
            Objective(ObjectiveType.Talk, "ba"));
        quest.itemRewards.Add(new ItemReward { itemId = "test_banh", amount = 2 });
        quest.nextQuestId = next.id;

        quests.StartQuest(quest);
        inventory.Add(material, 3);
        quests.Report(ObjectiveType.Talk, "ba");

        Assert.That(quests.IsCompleted("test_reward"), Is.True);
        Assert.That(inventory.Count("test_nguyen_lieu"), Is.EqualTo(1));
        Assert.That(inventory.Count("test_banh"), Is.EqualTo(2));
        Assert.That(quests.IsActive("test_next"), Is.True, "Talk 'ba' khong duoc tinh luon cho quest ke tiep");
    }

    [Test]
    public void FailedQuestCanBeRestarted()
    {
        var quest = Quest("test_fail", true, Objective(ObjectiveType.Defeat, "chuot", 3));
        quests.StartQuest(quest);
        quests.Report(ObjectiveType.Defeat, "chuot", 2);

        Assert.That(quests.FailQuest("test_fail"), Is.True);
        Assert.That(quests.Tracked, Is.Null);
        Assert.That(quests.StartQuest(quest), Is.True);
        Assert.That(quests.Get("test_fail").GetProgress(0), Is.Zero);
    }

    [Test]
    public void SampleQuestChainIsValid()
    {
        var ids = new HashSet<string>();
        var all = Resources.LoadAll<QuestData>(QuestDatabase.ResourcesFolder);
        foreach (var quest in all)
            Assert.That(ids.Add(quest.id), Is.True, "Trung id: " + quest.id);

        foreach (var quest in all)
        {
            Assert.That(quest.objectives.Count, Is.GreaterThan(0), quest.id + " chua co muc tieu");

            if (!string.IsNullOrEmpty(quest.nextQuestId))
                Assert.That(ids, Does.Contain(quest.nextQuestId), quest.id + " tro toi quest khong ton tai");

            if (!string.IsNullOrEmpty(quest.requiredQuestId))
                Assert.That(ids, Does.Contain(quest.requiredQuestId), quest.id + " can quest khong ton tai");

            foreach (var objective in quest.objectives)
            {
                if (objective.type == ObjectiveType.Collect)
                    Assert.That(Resources.Load<ItemData>(ItemDatabase.ResourcesFolder + "/" + FindItemAsset(objective.targetId)),
                        Is.Not.Null, quest.id + ": thieu ItemData '" + objective.targetId + "'");
            }
        }
    }

    [Test]
    public void ReportPartialProgressNotifiesTracker()
    {
        var quest = Quest("test_partial", true, Objective(ObjectiveType.Talk, "tre_em", 3));
        quests.StartQuest(quest);
        int changes = 0;
        quests.OnChanged += () => changes++;

        quests.Report(ObjectiveType.Talk, "tre_em");

        Assert.That(quests.Get("test_partial").GetProgress(0), Is.EqualTo(1));
        Assert.That(changes, Is.GreaterThan(0), "Tien do 1/3 phai bao cho Quest Tracker");
    }

    [Test]
    public void SaveDataRoundTripKeepsStateProgressAndTracked()
    {
        var a = Quest("test_save_a", true, Objective(ObjectiveType.Talk, "ba"), Objective(ObjectiveType.Talk, "tre_em", 3));
        var b = Quest("test_save_b", true, Objective(ObjectiveType.Talk, "ong_do"));
        quests.StartQuest(a);
        quests.Report(ObjectiveType.Talk, "ba");
        quests.Report(ObjectiveType.Talk, "tre_em", 2);
        quests.StartQuest(b);
        quests.Report(ObjectiveType.Talk, "ong_do");
        quests.Track("test_save_a");

        var data = quests.CreateSaveData();
        quests.ResetAll();
        quests.LoadSaveData(data);

        var loaded = quests.Get("test_save_a");
        Assert.That(loaded.State, Is.EqualTo(QuestState.Active));
        Assert.That(loaded.CurrentIndex, Is.EqualTo(1));
        Assert.That(loaded.GetProgress(1), Is.EqualTo(2));
        Assert.That(quests.IsCompleted("test_save_b"), Is.True);
        Assert.That(quests.Tracked, Is.SameAs(loaded));
    }

    [Test]
    public void LoadSkipsUnknownQuestsAndClampsProgress()
    {
        Quest("test_clamp", false, Objective(ObjectiveType.Defeat, "chuot", 3));
        var data = new QuestSaveData { trackedId = "khong_ton_tai" };
        data.quests.Add(new SavedQuest { id = "khong_ton_tai", state = QuestState.Active, progress = new int[1] });
        data.quests.Add(new SavedQuest { id = "test_clamp", state = QuestState.Active, progress = new[] { 99, 5 } });

        UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
            new System.Text.RegularExpressions.Regex("khong_ton_tai"));
        quests.LoadSaveData(data);

        Assert.That(quests.Get("khong_ton_tai"), Is.Null);
        Assert.That(quests.Get("test_clamp").GetProgress(0), Is.EqualTo(3));
        Assert.That(quests.Tracked.Quest.id, Is.EqualTo("test_clamp"));
    }

    [Test]
    public void AutoStartQuestsWaitForRequiredQuest()
    {
        var first = Quest("test_auto_first", true, Objective(ObjectiveType.Reach, "test_map"));
        first.autoStart = true;
        var second = Quest("test_auto_second", true, Objective(ObjectiveType.Talk, "ba"));
        second.autoStart = true;
        second.requiredQuestId = first.id;
        var manual = Quest("test_manual", true, Objective(ObjectiveType.Talk, "ba"));

        quests.StartAvailableQuests();
        Assert.That(quests.IsActive("test_auto_first"), Is.True);
        Assert.That(quests.GetState("test_auto_second"), Is.EqualTo(QuestState.NotStarted));
        Assert.That(quests.GetState("test_manual"), Is.EqualTo(QuestState.NotStarted));

        quests.Report(ObjectiveType.Reach, "test_map");
        Assert.That(quests.IsCompleted("test_auto_first"), Is.True);
        Assert.That(quests.IsActive("test_auto_second"), Is.True, "Xong quest truoc thi tu nhan quest sau");
    }

    [Test]
    public void RealQuestsArePlayableWithCurrentMaps()
    {
        // Moi quest tu nhan chi dung muc tieu lam duoc voi noi dung hien co (nhat do, vao map, duoi chuot,
        // noi chuyen / chon chu voi NPC da dat trong MapCho)
        var marketTalk = new[] { "nguoi_ban_hoa", "ong_do",
            // Nhiem vu phu (SideQuests): tra do cho ba / bac Sau (02_House), chi ban trai cay (MapCho)
            "ba", "bac_hang_xom", "nguoi_ban_trai_cay",
            // Cot truyen: gap Tung (nguoi ban cu) o san dinh 03
            StoryDialogues.FriendId };
        // Su kien Custom: xin chu o cho + cac buoc goi banh o nha ba (02_House: dat la dong, nhat / trai chieu, goi banh)
        var marketEvents = new[]
        {
            "xin_chu",
            BanhChungRecipe.LeafPlacedEvent, BanhChungRecipe.WrappedEvent,
            WovenMatQuestState.PickedEvent, WovenMatQuestState.PlacedEvent,
            // 03_ResidentialArea: LanternHangPoint (LanternHangInteraction.eventId)
            "treo_den_long", QuestManager.FlowerPurchaseTarget, QuestManager.SweepTarget, QuestManager.WipeTarget,
            // Noi banh: tu dem theo tui do / bon rua (BanhChungPrepTracker)
            BanhChungPrepTracker.BuyTarget, BanhChungPrepTracker.PrepTarget
        };
        foreach (var quest in Resources.LoadAll<QuestData>(QuestDatabase.ResourcesFolder))
        {
            if (!quest.autoStart)
                continue;

            foreach (var objective in quest.objectives)
            {
                Assert.That(objective.type == ObjectiveType.Collect || objective.type == ObjectiveType.Reach ||
                            (objective.type == ObjectiveType.Defeat && objective.targetId == QuestWorldEvents.RatTargetId) ||
                            (objective.type == ObjectiveType.Talk && System.Array.IndexOf(marketTalk, objective.targetId) >= 0) ||
                            (objective.type == ObjectiveType.Custom && System.Array.IndexOf(marketEvents, objective.targetId) >= 0) ||
                            (quest.id == QuestManager.LuckyMoneyQuestId && objective.type == ObjectiveType.Custom &&
                             objective.targetId != null && objective.targetId.StartsWith("li_xi:") &&
                             QuestManager.IsLuckyMoneyRecipient(objective.targetId.Substring("li_xi:".Length))),
                    Is.True, quest.id + ": muc tieu '" + objective.targetId + "' chua lam duoc trong map hien tai");
            }
        }
    }

    [Test]
    public void RealQuestsFollowPlayOrder()
    {
        var expected = new[] { "ve_nha_ba", "don_mai_nha", "noi_banh", "li_xi", "hai_loc", "den_long", "duoi_chuot",
            "dua_hau_bac_sau", "cho_hoa", "net_chu", "nhang_cho_ba", "nhat_trai_cay", "ban_cu" };
        var actual = new List<string>();
        foreach (var quest in QuestDatabase.AllInOrder())
        {
            if (quest.autoStart)
                actual.Add(quest.id);
        }

        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void AutoStartWaitsForItsDay()
    {
        var clock = DayNightManager.Instance;
        clock.ResetToStart();
        try
        {
            var later = Quest("test_day_29", true, Objective(ObjectiveType.Talk, "ba"));
            later.autoStart = true;
            later.availableFromDay = 29;

            quests.StartAvailableQuests();
            Assert.That(quests.GetState(later.id), Is.EqualTo(QuestState.NotStarted), "28 Tet chua mo viec 29");

            clock.SetTime(29, 7f * 60f); // sang ngay moi tu nhan
            Assert.That(quests.IsActive(later.id), Is.True);
        }
        finally
        {
            clock.ResetToStart();
        }
    }

    [Test]
    public void OptionalQuestIsNotFailedAtMidnight()
    {
        var clock = DayNightManager.Instance;
        clock.ResetToStart();
        try
        {
            var side = Quest("test_side", true, Objective(ObjectiveType.Talk, "ba"));
            side.optional = true;
            quests.StartQuest(side);
            clock.ResolveUnfinishedQuests();
            Assert.That(quests.IsActive(side.id), Is.True, "Nhiem vu phu khong bi tinh that bai");
        }
        finally
        {
            clock.ResetToStart();
        }
    }

    [Test]
    public void SideQuestDeliveryFlow()
    {
        // Qua dua cho bac Sau: anh ban dua dua qua -> mang ve cho bac Sau -> xong, qua dua bi lay lai
        var quest = QuestDatabase.Get(SideQuests.DuaHauQuest);
        Assert.That(quest, Is.Not.Null);
        Assert.That(quest.optional, Is.True);
        quests.StartQuest(quest);

        Assert.That(SideQuests.Pick("bac_hang_xom", true), Is.Null, "Chua co dua: bac chi nhac");
        Assert.That(SideQuests.Pick("bac_hang_xom", false), Is.Not.Null);
        var give = SideQuests.Pick("nguoi_ban_dua_hau", true);
        Assert.That(give, Is.Not.Null);
        Assert.That(give.giveItems[0].itemId, Is.EqualTo(SideQuests.DuaHauItem));

        inventory.Add(SideQuests.DuaHauItem, 1);
        Assert.That(SideQuests.Pick("nguoi_ban_dua_hau", true), Is.Null, "Da cam dua thi khong dua them");
        Assert.That(SideQuests.Pick("bac_hang_xom", true), Is.Not.Null);

        quests.Report(ObjectiveType.Talk, "bac_hang_xom");
        Assert.That(quests.IsCompleted(SideQuests.DuaHauQuest), Is.True);
        Assert.That(inventory.Count(SideQuests.DuaHauItem), Is.Zero, "Qua dua da dua cho bac");
    }

    /// <summary>Gia mua re nhat cua mot mon trong cac Shop o cho (Resources/Shops).</summary>
    private static int CheapestPrice(string itemId)
    {
        int best = int.MaxValue;
        foreach (var shop in Resources.LoadAll<ShopData>("Shops"))
            foreach (var entry in shop.items)
                if (entry != null && entry.item != null && entry.item.id == itemId)
                    best = Mathf.Min(best, entry.buyPrice);
        Assert.That(best, Is.LessThan(int.MaxValue), "Khong shop nao ban " + itemId);
        return best;
    }

    [Test]
    public void MainQuestCoinsCoverBanhChungIngredients()
    {
        // Ngay 29 ra cho: da co 100 xu khoi dau + xu cua viec ngay 28 va viec o cho (chi tinh viec chinh, khong can viec phu)
        int coins = 100;
        // cho_hoa khong tinh: mua dao (QuestManager.FlowerMarket) hoan thanh quest ma khong tra coinReward
        foreach (var id in new[] { "don_mai_nha", "duoi_chuot", "net_chu" })
            coins += QuestDatabase.Get(id).coinReward;

        // 5 banh: gao, dau, thit phai mua (la dong hai mien phi o 05 / nhat o cho)
        int cost = BanhChungRecipe.CakesForQuest * (
            BanhChungRecipe.RicePerCake * CheapestPrice("gao_nep") +
            BanhChungRecipe.BeansPerCake * CheapestPrice("dau_xanh") +
            BanhChungRecipe.PorkPerCake * CheapestPrice("thit_ba_chi"));
        // Canh dao dep (dat nhat) cung mua trong chuyen ra cho ngay 29
        cost += CheapestPrice(QuestManager.PremiumPeachItemId);

        Assert.That(coins, Is.GreaterThanOrEqualTo(cost), "Du xu mua canh dao + nguyen lieu goi " + BanhChungRecipe.CakesForQuest + " banh");
    }

    private static int ProgressOf(QuestProgress p, string target)
    {
        for (int i = 0; i < p.ObjectiveCount; i++)
            if (p.Quest.objectives[i].targetId == target)
                return p.GetProgress(i);
        Assert.Fail("Thieu muc tieu " + target);
        return -1;
    }

    /// <summary>Dat tien do noi_banh trong bo nho (LoadSaveData khong ghi file luu that).</summary>
    private QuestProgress NoiBanhWith(int bought, int prepared, int wrapped)
    {
        var quest = QuestDatabase.Get(BanhChungPrepTracker.QuestId);
        var progress = new int[quest.objectives.Count];
        for (int i = 0; i < progress.Length; i++)
        {
            string target = quest.objectives[i].targetId;
            progress[i] = target == BanhChungPrepTracker.BuyTarget ? bought
                : target == BanhChungPrepTracker.PrepTarget ? prepared
                : target == BanhChungRecipe.WrappedEvent ? wrapped : 0;
        }
        var data = new QuestSaveData();
        data.quests.Add(new SavedQuest { id = quest.id, objectiveSchemaVersion = 1, state = QuestState.Active, progress = progress });
        quests.LoadSaveData(data);
        return quests.Get(quest.id);
    }

    private static NpcDialogue BaNoiBanh() => new NpcDialogue { questId = "noi_banh", condition = NpcQuestCondition.Active };

    [Test]
    public void BanhChungBuyStepCountsWhatPlayerBought()
    {
        IngredientPreparationState.ResetForNewGame(); // chi trong bo nho, khong dung file luu that
        BanhChungPrepTracker.StepOverrideForTests = () => 0;
        try
        {
            var p = NoiBanhWith(0, 0, 0);
            inventory.Add("gao_nep", 10);
            inventory.Add("dau_xanh", 10);
            inventory.Add("thit_ba_chi", 6);
            inventory.Add("dong_leaf", 10);
            BanhChungPrepTracker.Measure(p, out int bought, out int prepared);
            Assert.That(bought, Is.EqualTo(26), "La dong khong tinh vao phan phai mua");
            Assert.That(prepared, Is.Zero, "Chua so che o bon rua");

            inventory.Add("gao_nep", 5);
            BanhChungPrepTracker.Measure(p, out bought, out _);
            Assert.That(bought, Is.EqualTo(26), "Mua du roi thi phan thua khong tinh them");
        }
        finally
        {
            BanhChungPrepTracker.StepOverrideForTests = null;
            IngredientPreparationState.ResetForNewGame();
        }
    }

    [Test]
    public void BaGuidesBuyThenPrepThenWrap()
    {
        NoiBanhWith(0, 0, 0);
        Assert.That(BanhChungPrepTracker.Stage(), Is.EqualTo(0));
        StringAssert.Contains("chợ", SideQuests.Override("ba", BaNoiBanh()).lines[0].text);

        NoiBanhWith(30, 12, 0);
        Assert.That(BanhChungPrepTracker.Stage(), Is.EqualTo(1));
        StringAssert.Contains("bồn rửa", SideQuests.Override("ba", BaNoiBanh()).lines[0].text);

        NoiBanhWith(30, 40, 0);
        Assert.That(BanhChungPrepTracker.Stage(), Is.EqualTo(2));
        Assert.That(SideQuests.Override("ba", BaNoiBanh()), Is.Null, "Mua + so che xong: ba noi cau cu (trai chieu, goi banh)");
        Assert.That(SideQuests.Override("bac_hang_xom", BaNoiBanh()), Is.Null, "Chi ba doi loi");
    }

    [Test]
    public void WrappedCakesCountAsBoughtAndPrepared()
    {
        IngredientPreparationState.ResetForNewGame();
        BanhChungPrepTracker.StepOverrideForTests = () => 3; // banh dang goi: 2 la + 1 gao da dat
        try
        {
            var p = NoiBanhWith(0, 0, 2);

            BanhChungPrepTracker.Measure(p, out int bought, out int prepared);
            // 2 banh = 4 moi loai; them 1 gao (buoc 3) -> gao 5, dau 4, thit 4; la 6
            Assert.That(bought, Is.EqualTo(5 + 4 + 4));
            Assert.That(prepared, Is.EqualTo(6 + 5 + 4 + 4));
        }
        finally
        {
            BanhChungPrepTracker.StepOverrideForTests = null;
        }
    }

    [Test]
    public void OldNoiBanhSaveKeepsProgressAfterNewObjectives()
    {
        // File luu truoc 14/12: [dat la, lat tre, nhat chieu, trai chieu, goi banh]
        var data = new QuestSaveData();
        data.quests.Add(new SavedQuest
        {
            id = BanhChungPrepTracker.QuestId, objectiveSchemaVersion = 0, state = QuestState.Active,
            progress = new[] { 1, 0, 1, 1, 3 }
        });
        quests.LoadSaveData(data);

        var p = quests.Get(BanhChungPrepTracker.QuestId);
        Assert.That(ProgressOf(p, "la_dong_da_dat"), Is.EqualTo(1));
        Assert.That(ProgressOf(p, "chieu_da_nhat"), Is.EqualTo(1));
        Assert.That(ProgressOf(p, "chieu_da_trai"), Is.EqualTo(1));
        Assert.That(ProgressOf(p, BanhChungRecipe.WrappedEvent), Is.EqualTo(3));
        Assert.That(ProgressOf(p, BanhChungPrepTracker.BuyTarget), Is.Zero);

        // Luu lai la ban moi, nap lai khong bi ghep sai lan nua
        var again = quests.CreateSaveData();
        quests.LoadSaveData(again);
        Assert.That(ProgressOf(quests.Get(BanhChungPrepTracker.QuestId), BanhChungRecipe.WrappedEvent), Is.EqualTo(3));
    }

    [Test]
    public void SideQuestItemsExist()
    {
        foreach (var id in new[] { SideQuests.DuaHauItem, SideQuests.NhangItem, SideQuests.TraiCayItem, SideQuests.TraiCayReward })
            Assert.That(FindItemAsset(id), Is.Not.EqualTo("__missing__"), "Thieu ItemData " + id);
        foreach (var id in new[] { SideQuests.DuaHauItem, SideQuests.NhangItem, SideQuests.TraiCayItem, SideQuests.TraiCayReward })
            Assert.That(ItemDatabase.Get(id).icon, Is.Not.Null, "Thieu icon cho " + id);
    }

    private static string FindItemAsset(string id)
    {
        foreach (var item in Resources.LoadAll<ItemData>(ItemDatabase.ResourcesFolder))
        {
            if (item.id == id)
                return item.name;
        }

        return "__missing__";
    }
}
