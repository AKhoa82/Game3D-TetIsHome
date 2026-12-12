using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>Runs in EditMode with an in-memory commit sink, never the player's save folder.</summary>
public class LuckyMoneyEditModeTests
{
    private QuestManager quests;
    private InventoryManager inventory;
    private VillageTrustManager trust;
    private QuestSaveData beforeQuests;
    private InventorySaveData beforeInventory;
    private VillageTrustSaveData beforeTrust;
    private List<SaveFileWrite> committed;
    private static readonly string[] Kids = { "be_na", "be_bi", "be_ti" };

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance;
        inventory = InventoryManager.Instance;
        trust = VillageTrustManager.Instance;
        beforeQuests = quests.CreateSaveData();
        beforeInventory = inventory.CreateSaveData();
        beforeTrust = trust.CreateSaveData();
        quests.ResetAll();
        inventory.Clear();
        trust.LoadSaveData(new VillageTrustSaveData { value = 50 }, false);
        trust.HookQuests();
        committed = null;
        quests.StartQuest("li_xi");
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll();
        inventory.LoadSaveData(beforeInventory);
        quests.LoadSaveData(beforeQuests);
        trust.LoadSaveData(beforeTrust, false);
    }

    private LuckyMoneyGiftResult Give(string kid, bool accept = true)
    {
        var method = typeof(QuestManager).GetMethod("TryGiveLuckyMoney", BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { typeof(string), typeof(Func<SaveFileWrite[], bool>) }, null);
        Func<SaveFileWrite[], bool> persist = writes =>
        {
            if (accept) committed = writes.ToList();
            return accept;
        };
        return (LuckyMoneyGiftResult)method.Invoke(quests, new object[] { kid, persist });
    }

    [Test]
    public void CollectingThreeDoesNotFinishOrConsumeAnything()
    {
        inventory.Add("lucky_money", 3);
        Assert.That(quests.IsActive("li_xi"), Is.True);
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(3));
        Assert.That(Kids.All(k => !quests.HasReceivedLuckyMoney(k)), Is.True);
        Assert.That(trust.Value, Is.EqualTo(50));
    }

    [Test]
    public void MissingEnvelopeDoesNotAdvanceOrSave()
    {
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.MissingEnvelope));
        Assert.That(quests.HasReceivedLuckyMoney("be_na"), Is.False);
        Assert.That(committed, Is.Null);
    }

    [TestCase("be_na")]
    [TestCase("be_bi")]
    [TestCase("be_ti")]
    public void EachChildCostsOneAndCannotReceiveTwice(string kid)
    {
        inventory.Add("lucky_money", 3);
        Assert.That(Give(kid), Is.EqualTo(LuckyMoneyGiftResult.Success));
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(2));
        Assert.That(quests.HasReceivedLuckyMoney(kid), Is.True);
        Assert.That(Give(kid), Is.EqualTo(LuckyMoneyGiftResult.AlreadyReceived));
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(2));
        Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(committed.Select(w => w.key), Is.EquivalentTo(new[] { "inventory", "quests" }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RejectedCommitRestoresInventoryAndProgressIncludingFinalGift(bool finalGift)
    {
        inventory.Add("lucky_money", 3);
        if (finalGift) { Give("be_na"); Give("be_bi"); }
        string before = JsonUtility.ToJson(inventory.CreateSaveData());
        string questBefore = JsonUtility.ToJson(quests.CreateSaveData());
        Assert.That(Give("be_ti", false), Is.EqualTo(LuckyMoneyGiftResult.SaveFailed));
        Assert.That(JsonUtility.ToJson(inventory.CreateSaveData()), Is.EqualTo(before));
        Assert.That(JsonUtility.ToJson(quests.CreateSaveData()), Is.EqualTo(questBefore));
        Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(Give("be_ti"), Is.EqualTo(LuckyMoneyGiftResult.Success), "Retry must succeed without a lost envelope.");
    }

    [TestCase("be_na", "be_bi", "be_ti")]
    [TestCase("be_ti", "be_na", "be_bi")]
    public void ThirdDistinctChildCommitsCompletionAndTrustExactlyOnce(string a, string b, string c)
    {
        inventory.Add("lucky_money", 4);
        int completions = 0;
        Action<QuestProgress> listener = p => { if (p.Quest.id == "li_xi") completions++; };
        quests.OnQuestCompleted += listener;
        try
        {
            Give(a); Give(b); Give(c);
            Assert.That(quests.IsCompleted("li_xi"), Is.True);
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(trust.Value, Is.EqualTo(55));
            Assert.That(inventory.Count("lucky_money"), Is.EqualTo(1));
            Assert.That(committed.Select(w => w.key), Is.EquivalentTo(new[] { "inventory", "quests", "trust" }));
            var questSave = JsonUtility.FromJson<QuestSaveData>(committed.Single(w => w.key == "quests").json);
            Assert.That(questSave.quests.Single(q => q.id == "li_xi").state, Is.EqualTo(QuestState.Completed));
            Assert.That(JsonUtility.FromJson<VillageTrustSaveData>(committed.Single(w => w.key == "trust").json).value, Is.EqualTo(55));
            foreach (string kid in Kids) Assert.That(Give(kid), Is.EqualTo(LuckyMoneyGiftResult.AlreadyReceived));
            Assert.That(completions, Is.EqualTo(1));
            Assert.That(trust.Value, Is.EqualTo(55));
        }
        finally { quests.OnQuestCompleted -= listener; }
    }

    [Test]
    public void ReloadedCommittedSnapshotsRememberRecipientAndInventory()
    {
        inventory.Add("lucky_money", 3);
        Give("be_bi");
        var questData = JsonUtility.FromJson<QuestSaveData>(committed.Single(w => w.key == "quests").json);
        var bagData = JsonUtility.FromJson<InventorySaveData>(committed.Single(w => w.key == "inventory").json);
        quests.ResetAll();
        inventory.LoadSaveData(bagData);
        quests.LoadSaveData(questData);
        Assert.That(quests.HasReceivedLuckyMoney("be_bi"), Is.True);
        Assert.That(Give("be_bi"), Is.EqualTo(LuckyMoneyGiftResult.AlreadyReceived));
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(2));
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.Success));
        Assert.That(Give("be_ti"), Is.EqualTo(LuckyMoneyGiftResult.Success));
        Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void OldCollectProgressIsNotInterpretedAsAnAlreadyGiftedChild()
    {
        inventory.Add("lucky_money", 1);
        var old = new QuestSaveData();
        old.quests.Add(new SavedQuest { id = "li_xi", state = QuestState.Active, progress = new[] { 1 } });
        quests.LoadSaveData(old);
        Assert.That(quests.HasReceivedLuckyMoney("be_na"), Is.False);
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(1));
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.Success));
    }

    [Test]
    public void OldCompletedQuestStaysCompletedWithoutAwardingAgain()
    {
        var old = new QuestSaveData();
        old.quests.Add(new SavedQuest { id = "li_xi", state = QuestState.Completed, progress = new[] { 1 } });
        quests.LoadSaveData(old);
        inventory.Add("lucky_money", 3);
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.QuestInactive));
        Assert.That(quests.IsCompleted("li_xi"), Is.True);
        Assert.That(inventory.Count("lucky_money"), Is.EqualTo(3));
        Assert.That(trust.Value, Is.EqualTo(50));
    }

    [Test]
    public void ResettingQuestClearsRecipientsAndInactiveQuestCannotConsume()
    {
        inventory.Add("lucky_money", 3);
        Give("be_na");
        quests.ResetAll();
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.QuestInactive));
        quests.StartQuest("li_xi");
        Assert.That(quests.HasReceivedLuckyMoney("be_na"), Is.False);
        Assert.That(Give("be_na"), Is.EqualTo(LuckyMoneyGiftResult.Success));
    }

    [Test]
    public void ArbitraryCustomReportsCannotBypassEnvelopeTransaction()
    {
        Assert.That(quests.Report(ObjectiveType.Custom, "li_xi:be_na"), Is.False);
        Assert.That(quests.HasReceivedLuckyMoney("be_na"), Is.False);
        Assert.That(Give("not_a_child"), Is.EqualTo(LuckyMoneyGiftResult.InvalidRecipient));
    }

    [Test]
    public void AddedChoicesPreserveHelpAndDeferringHasNoSideEffects()
    {
        var go = new GameObject("Lucky money test NPC");
        try
        {
            var npc = go.AddComponent<NPCController>();
            npc.Configure("be_na", "Bé Na", NpcState.Idle, Color.white);
            var recipient = go.AddComponent<LuckyMoneyRecipient>();
            var help = NpcHelpOffers.ChoicesFor("be_na", "Bé Na");
            var choices = recipient.AppendChoices(help);
            Assert.That(choices.Count, Is.EqualTo(4));
            Assert.That(choices[0].itemId, Is.Null.Or.Empty);
            Assert.That(choices[0].eventId, Is.Null.Or.Empty);
            Assert.That(choices[0].trustDelta, Is.Zero);
            Assert.That(choices[2], Is.SameAs(help[0]));
            DialogueUI.ApplyChoice(choices[0]);
            Assert.That(choices[0].reply[0].text, Does.Contain("chưa có bao lì xì"));
            DialogueUI.ApplyChoice(choices[1]);
            Assert.That(quests.HasReceivedLuckyMoney("be_na"), Is.False);
            Assert.That(trust.Value, Is.EqualTo(50));
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }
}
