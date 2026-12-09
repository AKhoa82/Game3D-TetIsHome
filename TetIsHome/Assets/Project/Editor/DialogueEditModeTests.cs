using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class DialogueEditModeTests
{
    private readonly List<QuestData> created = new List<QuestData>();
    private VillageTrustManager trust;
    private QuestManager quests;

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance;
        quests.ResetAll();
        trust = VillageTrustManager.Instance;
        trust.ResetToStart();
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll();
        trust.ResetToStart();
        foreach (var quest in created)
        {
            QuestDatabase.Unregister(quest.id);
            Object.DestroyImmediate(quest);
        }
        created.Clear();
    }

    [Test]
    public void ChoiceTrustDeltaChangesVillageTrust()
    {
        int start = trust.Value;

        DialogueUI.ApplyChoice(new DialogueChoice("Dạ, con phụ bà ngay", trustDelta: 5));
        Assert.That(trust.Value, Is.EqualTo(start + 5));

        DialogueUI.ApplyChoice(new DialogueChoice("Để sau đi bà", trustDelta: -3));
        Assert.That(trust.Value, Is.EqualTo(start + 2));
    }

    [Test]
    public void ChoiceEventIdReportsCustomObjectiveAndFiresEvent()
    {
        var quest = ScriptableObject.CreateInstance<QuestData>();
        quest.id = "test_dialogue_event";
        quest.objectives = new List<QuestObjective>
        {
            new QuestObjective { type = ObjectiveType.Custom, targetId = "chon_chu_phuc", amount = 1 }
        };
        created.Add(quest);
        QuestDatabase.Register(quest);
        quests.StartQuest(quest);

        string received = null;
        System.Action<string> handler = id => received = id;
        DialogueUI.DialogueEvent += handler;
        try
        {
            DialogueUI.ApplyChoice(new DialogueChoice("Chữ Phúc", eventId: "chon_chu_phuc"));
        }
        finally
        {
            DialogueUI.DialogueEvent -= handler;
        }

        Assert.That(received, Is.EqualTo("chon_chu_phuc"));
        Assert.That(quests.IsCompleted("test_dialogue_event"), Is.True);
    }

    [Test]
    public void CalligraphyChoiceGivesTheChosenWord()
    {
        var inventory = InventoryManager.Instance;
        inventory.Clear();
        try
        {
            DialogueUI.ApplyChoice(new DialogueChoice("Chữ Bình", eventId: "xin_chu") { itemId = "chu_binh" });

            Assert.That(inventory.Count("chu_binh"), Is.EqualTo(1));
            Assert.That(inventory.Count("chu_phuc"), Is.EqualTo(0));
            Assert.That(ItemDatabase.Get("chu_binh").displayName, Is.EqualTo("Chữ Bình"));
        }
        finally
        {
            inventory.Clear();
        }
    }

    [Test]
    public void NeutralChoiceChangesNothing()
    {
        int start = trust.Value;
        DialogueUI.ApplyChoice(new DialogueChoice("Dạ."));
        DialogueUI.ApplyChoice(null);
        Assert.That(trust.Value, Is.EqualTo(start));
    }
}
