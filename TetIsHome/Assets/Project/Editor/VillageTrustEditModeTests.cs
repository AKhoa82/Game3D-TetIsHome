using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class VillageTrustEditModeTests
{
    private readonly List<Object> created = new List<Object>();
    private VillageTrustManager trust;
    private QuestManager quests;

    private QuestData Quest(string id, int reward, int penalty)
    {
        var quest = ScriptableObject.CreateInstance<QuestData>();
        quest.id = id;
        quest.title = id;
        quest.trustReward = reward;
        quest.trustPenalty = penalty;
        quest.objectives = new List<QuestObjective>
        {
            new QuestObjective { type = ObjectiveType.Talk, targetId = "test_ba", amount = 1 }
        };
        created.Add(quest);
        QuestDatabase.Register(quest);
        return quest;
    }

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance;
        quests.ResetAll();
        trust = VillageTrustManager.Instance;
        trust.HookQuests();
        trust.ResetToStart();
    }

    [TearDown]
    public void TearDown()
    {
        quests.ResetAll();
        trust.ResetToStart();
        foreach (var obj in created)
        {
            if (obj is QuestData quest)
                QuestDatabase.Unregister(quest.id);
            if (obj) Object.DestroyImmediate(obj);
        }
        created.Clear();
    }

    [Test]
    public void StartsAt50InMediumTierLikeScript()
    {
        // Kich ban: ban dau 50/100; A >= 80, B 50-79, C < 50
        Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(trust.Tier, Is.EqualTo(VillageTrustTier.Medium));
        Assert.That(trust.MediumThreshold, Is.EqualTo(50));
        Assert.That(trust.HighThreshold, Is.EqualTo(80));
    }

    [Test]
    public void AddClampsAndReportsAppliedAmount()
    {
        int changes = 0;
        int lastDelta = 0;
        trust.OnChanged += (value, delta, reason) => { changes++; lastDelta = delta; };

        Assert.That(trust.Add(200, "test"), Is.EqualTo(VillageTrustManager.MaxValue - 50));
        Assert.That(trust.Value, Is.EqualTo(VillageTrustManager.MaxValue));
        Assert.That(trust.Add(5), Is.Zero, "Da toi da thi khong cong them");
        Assert.That(trust.Add(-500), Is.EqualTo(-VillageTrustManager.MaxValue));
        Assert.That(trust.Value, Is.EqualTo(VillageTrustManager.MinValue));
        Assert.That(changes, Is.EqualTo(2));
        Assert.That(lastDelta, Is.EqualTo(-VillageTrustManager.MaxValue));
    }

    [Test]
    public void TierFollowsThresholds()
    {
        Assert.That(trust.TierOf(trust.MediumThreshold - 1), Is.EqualTo(VillageTrustTier.Low));
        Assert.That(trust.TierOf(trust.MediumThreshold), Is.EqualTo(VillageTrustTier.Medium));
        Assert.That(trust.TierOf(trust.HighThreshold - 1), Is.EqualTo(VillageTrustTier.Medium));
        Assert.That(trust.TierOf(trust.HighThreshold), Is.EqualTo(VillageTrustTier.High));
    }

    [Test]
    public void CompletingQuestAddsTrustReward()
    {
        var quest = Quest("test_trust_done", 10, 0);
        quests.StartQuest(quest);
        quests.Report(ObjectiveType.Talk, "test_ba");

        Assert.That(trust.Value, Is.EqualTo(60));
        Assert.That(trust.History[trust.History.Count - 1].reason, Does.Contain("test_trust_done"));
    }

    [Test]
    public void FailingQuestSubtractsPenalty()
    {
        var quest = Quest("test_trust_fail", 10, 5);
        quests.StartQuest(quest);
        quests.FailQuest(quest.id);

        Assert.That(trust.Value, Is.EqualTo(45));
    }

    [Test]
    public void SaveDataRoundTrip()
    {
        trust.Add(12, "giup ba");
        var data = JsonUtility.FromJson<VillageTrustSaveData>(JsonUtility.ToJson(trust.CreateSaveData()));

        trust.ResetToStart();
        trust.LoadSaveData(data);

        Assert.That(trust.Value, Is.EqualTo(62));
        Assert.That(trust.History.Count, Is.EqualTo(1));
        Assert.That(trust.History[0].reason, Is.EqualTo("giup ba"));
    }

    [Test]
    public void RealQuestsCanReachBestEnding()
    {
        // Lam het cac nhiem vu tu nhan hien co phai du diem len muc Gan bo
        int total = trust.Value;
        foreach (var quest in Resources.LoadAll<QuestData>(QuestDatabase.ResourcesFolder))
        {
            if (quest.autoStart)
                total += quest.trustReward;
        }

        Assert.That(trust.TierOf(total), Is.EqualTo(VillageTrustTier.High), "Tong diem toi da: " + total);
    }

    [Test]
    public void AddOnceCountsOnlyOncePerKeyAndSurvivesSave()
    {
        Assert.That(trust.AddOnce("test:once", 5, "giup"), Is.EqualTo(5));
        Assert.That(trust.AddOnce("test:once", 5, "giup"), Is.Zero);
        Assert.That(trust.Value, Is.EqualTo(55));

        var data = JsonUtility.FromJson<VillageTrustSaveData>(JsonUtility.ToJson(trust.CreateSaveData()));
        trust.ResetToStart();
        Assert.That(trust.HasAwarded("test:once"), Is.False, "New Game xoa danh sach");

        trust.LoadSaveData(data);
        Assert.That(trust.HasAwarded("test:once"), Is.True);
        Assert.That(trust.AddOnce("test:once", 5), Is.Zero, "Nap lai van khong cong lan 2");
    }

    [Test]
    public void DialogueChoiceTrustCannotBeFarmed()
    {
        var choice = new DialogueChoice("Chuc ba nam moi", 5);
        DialogueUI.ApplyChoice(choice);
        DialogueUI.ApplyChoice(choice);
        Assert.That(trust.Value, Is.EqualTo(55));
    }

    [Test]
    public void HelpingNpcGivesFiveOnceThenOfferDisappears()
    {
        var choices = NpcHelpOffers.ChoicesFor("ba", "Bà");
        Assert.That(choices, Is.Not.Null);
        Assert.That(choices[0].trustDelta, Is.EqualTo(VillageTrustEvents.HelpNpcPoints));
        Assert.That(choices[1].trustDelta, Is.Zero, "Lua chon chao khong cong diem");

        DialogueUI.ApplyChoice(choices[0]);
        Assert.That(trust.Value, Is.EqualTo(55));
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà"), Is.Null, "Giup roi thi khong hoi lai");
        Assert.That(NpcHelpOffers.ChoicesFor("khach_cho_test", "Khach"), Is.Null, "NPC khong co trong bang");
    }

    [Test]
    public void MarketProtectionQuestGivesEventBonus()
    {
        // Quest su kien rieng cho test (khong dung id that de khong go quest that khoi QuestDatabase)
        Assert.That(VillageTrustEvents.QuestBonus.ContainsKey("bao_ke_cho"), Is.True);
        VillageTrustEvents.QuestBonus["test_event_quest"] = ("event:test", VillageTrustEvents.EventPoints, "Test su kien");
        try
        {
            var quest = Quest("test_event_quest", 0, 0);
            quests.StartQuest(quest);
            quests.Report(ObjectiveType.Talk, "test_ba");
            Assert.That(trust.Value, Is.EqualTo(50 + VillageTrustEvents.EventPoints));
        }
        finally
        {
            VillageTrustEvents.QuestBonus.Remove("test_event_quest");
        }
    }

    [Test]
    public void FinalBattleLossesMatchScript()
    {
        trust.Add(40);
        Assert.That(VillageTrustEvents.MaiDestroyed(), Is.EqualTo(-20));
        Assert.That(VillageTrustEvents.MaiDestroyed(), Is.Zero, "Cay mai chi tinh 1 lan");
        Assert.That(VillageTrustEvents.PotDestroyed(), Is.EqualTo(-10));
        Assert.That(VillageTrustEvents.HouseDestroyed("a"), Is.EqualTo(-10));
        Assert.That(trust.Value, Is.EqualTo(50));
    }
}
