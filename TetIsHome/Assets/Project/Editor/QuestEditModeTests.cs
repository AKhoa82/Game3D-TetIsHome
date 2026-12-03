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
            if (obj) Object.DestroyImmediate(obj);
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

            foreach (var objective in quest.objectives)
            {
                if (objective.type == ObjectiveType.Collect)
                    Assert.That(Resources.Load<ItemData>(ItemDatabase.ResourcesFolder + "/" + FindItemAsset(objective.targetId)),
                        Is.Not.Null, quest.id + ": thieu ItemData '" + objective.targetId + "'");
            }
        }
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
