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
        var marketTalk = new[] { "nguoi_ban_hoa", "ong_do" };
        // Su kien Custom: xin chu o cho + cac buoc goi banh o nha ba (02_House: dat la dong, nhat / trai chieu, goi banh)
        var marketEvents = new[]
        {
            "xin_chu",
            BanhChungRecipe.LeafPlacedEvent, BanhChungRecipe.WrappedEvent,
            WovenMatQuestState.PickedEvent, WovenMatQuestState.PlacedEvent,
            // 03_ResidentialArea: LanternHangPoint (LanternHangInteraction.eventId)
            "treo_den_long", QuestManager.FlowerPurchaseTarget, QuestManager.SweepTarget, QuestManager.WipeTarget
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
        var expected = new[] { "ve_nha_ba", "don_mai_nha", "noi_banh", "li_xi", "hai_loc", "den_long", "duoi_chuot", "cho_hoa", "net_chu" };
        var actual = new List<string>();
        foreach (var quest in QuestDatabase.AllInOrder())
        {
            if (quest.autoStart)
                actual.Add(quest.id);
        }

        Assert.That(actual, Is.EqualTo(expected));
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
