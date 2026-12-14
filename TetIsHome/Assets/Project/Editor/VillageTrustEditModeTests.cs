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

    /// <summary>
    /// Niem Tin sau giao thua khi bo do 'missed' viec chinh (bo viec it diem truoc), co / khong lam het phan phu.
    /// Cong tung buoc co tran 100 (giong game), tru phat luc 23:59.
    /// </summary>
    private static int FinalTrust(int missed, bool allExtras)
    {
        var main = new List<QuestData>();
        foreach (var quest in Resources.LoadAll<QuestData>(QuestDatabase.ResourcesFolder))
            if (quest.autoStart && !quest.optional && quest.trustPenalty > 0)
                main.Add(quest);
        main.Sort((a, b) => a.trustReward.CompareTo(b.trustReward));

        int value = 50;
        int extras = allExtras ? NpcHelpOffersCount * VillageTrustEvents.HelpNpcPoints + VillageTrustEvents.EventPoints : 0;
        for (int i = missed; i < main.Count; i++)
            value = Mathf.Min(100, value + main[i].trustReward);
        value = Mathf.Min(100, value + extras);
        for (int i = 0; i < missed && i < main.Count; i++)
            value = Mathf.Max(0, value - main[i].trustPenalty);
        return value;
    }

    private const int NpcHelpOffersCount = 10;

    [Test]
    public void EndingReflectsHowManyMainTasksWereDone()
    {
        // Lam het phan phu (giup 10 NPC + bao ve cho): A can >= 6/8 viec chinh
        Assert.That(FinalTrust(2, true), Is.GreaterThanOrEqualTo(80), "Bo 2 viec van A");
        Assert.That(FinalTrust(3, true), Is.LessThan(80), "Bo 3 viec thi khong con A");
        // Khong giup ai: A can 7/8
        Assert.That(FinalTrust(1, false), Is.GreaterThanOrEqualTo(80));
        Assert.That(FinalTrust(2, false), Is.LessThan(80));
        // Bo gan het thi ra C du co giup NPC
        Assert.That(FinalTrust(6, true), Is.LessThan(50));
        Assert.That(FinalTrust(8, true), Is.LessThan(50), "Khong lam gi ma van giup het NPC");
    }

    [Test]
    public void HelpOfferMatchesWhatNpcIsTalkingAbout()
    {
        string casual = NpcHelpOffers.ChoicesFor("ba", "Bà")[0].text; // "bop vai"

        // Ba dang nho duoi chuot: cau giup ve chuot, khong phai "bop vai"
        var rats = new NpcDialogue { questId = "duoi_chuot", condition = NpcQuestCondition.Active };
        var ratHelp = NpcHelpOffers.ChoicesFor("ba", "Bà", rats);
        Assert.That(ratHelp, Is.Not.Null);
        StringAssert.Contains("chuột", ratHelp[0].text);
        Assert.That(ratHelp[0].text, Is.Not.EqualTo(casual));

        // Noi chuyen phiem / da xong viec: cau giup chung
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà", null)[0].text, Is.EqualTo(casual));
        var done = new NpcDialogue { questId = "duoi_chuot", condition = NpcQuestCondition.Completed };
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà", done)[0].text, Is.EqualTo(casual));

        // Viec chua co cau rieng: khong hoi gi (khong chen cau lac de)
        var other = new NpcDialogue { questId = "hai_loc", condition = NpcQuestCondition.Active };
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà", other), Is.Null);

        // Nhiem vu phu: luc nhac va luc nhan do co cau khac nhau
        quests.StartQuest(SideQuests.NhangQuest);
        var remind = NpcHelpOffers.ChoicesFor("ba", "Bà", SideQuests.Pick("ba", false));
        Assert.That(remind, Is.Not.Null);
        InventoryManager.Instance.Add(SideQuests.NhangItem, 1);
        var receive = NpcHelpOffers.ChoicesFor("ba", "Bà", SideQuests.Pick("ba", true));
        Assert.That(receive, Is.Not.Null);
        Assert.That(receive[0].text, Is.Not.EqualTo(remind[0].text));
        InventoryManager.Instance.Remove(SideQuests.NhangItem, 1);

        // Van chi giup 1 lan moi NPC
        trust.AddOnce(VillageTrustEvents.HelpKey("ba"), 5, "giup");
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà", rats), Is.Null);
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
        Assert.That(trust.Value, Is.EqualTo(50 + VillageTrustEvents.HelpNpcPoints));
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
