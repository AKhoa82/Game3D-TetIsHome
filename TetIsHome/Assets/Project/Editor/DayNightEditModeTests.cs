using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class DayNightEditModeTests
{
    private readonly List<QuestData> created = new List<QuestData>();
    private DayNightManager clock;
    private QuestManager quests;

    private QuestData Quest(string id)
    {
        var quest = ScriptableObject.CreateInstance<QuestData>();
        quest.id = id;
        quest.title = id;
        quest.objectives = new List<QuestObjective>
        {
            new QuestObjective { type = ObjectiveType.Custom, targetId = id + "_done", amount = 1 }
        };
        created.Add(quest);
        QuestDatabase.Register(quest);
        return quest;
    }

    private void Finish(QuestData quest)
    {
        quests.StartQuest(quest);
        quests.Report(ObjectiveType.Custom, quest.id + "_done");
        Assert.That(quests.IsCompleted(quest.id), Is.True);
    }

    /// <summary>
    /// Xong 1 quest la game tu nhan cac quest that "tu bat dau" (vd ve_nha_ba) -> chung dang lam va chan viec tua toi giao thua.
    /// Test "xong het viec" bo cac quest that do di (tinh that bai) de chi xet quest gia cua test.
    /// </summary>
    private void DropRealQuests()
    {
        foreach (var p in quests.GetQuests(QuestState.Active))
        {
            if (!p.Quest.id.StartsWith("test_dn"))
                quests.FailQuest(p.Quest.id);
        }
    }

    /// <summary>Cho thoi gian troi tung buoc nho toi khi dieu kien dung (toi da maxSeconds giay that).</summary>
    private void RunUntil(System.Func<bool> done, float maxSeconds = 2000f)
    {
        for (float t = 0f; t < maxSeconds && !done(); t += 0.1f)
            clock.Tick(0.1f);
        Assert.That(done(), Is.True, "Het thoi gian cho");
    }

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance;
        quests.ResetAll();
        clock = DayNightManager.Instance;
        clock.HookQuests();
        clock.AutoAdvanceDay = true;
        clock.DoneDayGraceSeconds = 30f;
        clock.SetMilestones(new List<DayMilestone>
        {
            new DayMilestone { day = 28, requiredQuestIds = new List<string> { "test_dn_28" } },
            new DayMilestone { day = 29, requiredQuestIds = new List<string> { "test_dn_29" } },
            new DayMilestone { day = 30, requiredQuestIds = new List<string> { "test_dn_30" } },
        });
        clock.ResetToStart();
    }

    [TearDown]
    public void TearDown()
    {
        clock.HoldAtNight = false;
        quests.ResetAll();
        clock.SetMilestones(DayNightManager.DefaultMilestones());
        clock.ResetToStart();
        foreach (var quest in created)
        {
            QuestDatabase.Unregister(quest.id);
            Object.DestroyImmediate(quest);
        }
        created.Clear();
    }

    [Test]
    public void NpcsGoHomeAt20NotAtSunset()
    {
        float start = 6f * 60f + 30f, home = 20f * 60f;
        Assert.That(DayNightManager.NightFactorAt(18.5f * 60f), Is.GreaterThan(0.5f), "18:30 troi da toi");
        Assert.That(DayNightManager.NpcsAtHomeAt(18.5f * 60f, home, start), Is.False, "nhung NPC van con trong lang");
        Assert.That(DayNightManager.NpcsAtHomeAt(19.99f * 60f, home, start), Is.False);
        Assert.That(DayNightManager.NpcsAtHomeAt(20f * 60f, home, start), Is.True);
        Assert.That(DayNightManager.NpcsAtHomeAt(23.9f * 60f, home, start), Is.True);
        Assert.That(DayNightManager.NpcsAtHomeAt(start, home, start), Is.False, "sang ngay moi quay lai");

        clock.SetTime(29, 19.5f * 60f);
        Assert.That(clock.IsNight, Is.True);
        Assert.That(clock.NpcsAtHome, Is.False);
        clock.SetTime(29, 20.25f * 60f);
        Assert.That(clock.NpcsAtHome, Is.True);
    }

    [Test]
    public void SceneCanSendNpcsHomeEarlier()
    {
        Assert.That(DayNightSceneSettings.NpcHomeMinutesFor(null), Is.EqualTo(-1f), "khong co cai dat -> gio chung");

        var go = new GameObject("test settings");
        try
        {
            var settings = go.AddComponent<DayNightSceneSettings>();
            Assert.That(DayNightSceneSettings.NpcHomeMinutesFor(settings), Is.EqualTo(-1f), "mac dinh -1");
            settings.npcHomeMinutes = 16f * 60f;
            float market = DayNightSceneSettings.NpcHomeMinutesFor(settings);

            clock.SetTime(29, 15.9f * 60f);
            Assert.That(clock.NpcsAtHomeWith(market), Is.False);
            clock.SetTime(29, 16f * 60f);
            Assert.That(clock.NpcsAtHomeWith(market), Is.True, "cho Tet: 16:00 ve");
            Assert.That(clock.NpcsAtHomeWith(-1f), Is.False, "map khac: con o lai toi 20:00");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void StartsOn28thMorning()
    {
        Assert.That(clock.Day, Is.EqualTo(28));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("06:30"));
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day));
        Assert.That(clock.IsNight, Is.False);
    }

    [Test]
    public void DayEndsAtDuskEvenIfMilestoneNotDone()
    {
        var unfinished = Quest("test_dn_28");
        quests.StartQuest(unfinished);

        RunUntil(() => clock.Day == 29 && clock.CurrentPhase == DayNightManager.Phase.Day);

        // Viec ngay 28 chua xong van con dang lam, lam tiep duoc o ngay 29
        Assert.That(quests.GetState(unfinished.id), Is.EqualTo(QuestState.Active));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("06:30"));
    }

    [Test]
    public void WarnsOnceHalfAnHourBeforeDayEnds()
    {
        var warned = new List<string>();
        System.Action<int> onWarn = d => warned.Add(d + "@" + DayNightManager.ClockLabel(clock.Minutes));
        clock.OnDuskWarning += onWarn;
        try
        {
            RunUntil(() => clock.CurrentPhase == DayNightManager.Phase.Dusk);
        }
        finally
        {
            clock.OnDuskWarning -= onWarn;
        }

        Assert.That(warned, Is.EqualTo(new[] { "28@20:30" }));
    }

    [Test]
    public void Day30WarnsHalfAnHourBeforeMidnightNotBeforeEve()
    {
        quests.StartQuest(Quest("test_dn_left30"));
        DropRealQuests();
        var warned = new List<string>();
        System.Action<int> onWarn = d => warned.Add(d + "@" + DayNightManager.ClockLabel(clock.Minutes));
        clock.OnDuskWarning += onWarn;
        try
        {
            clock.SetTime(30, 18f * 60f);
            RunUntil(() => clock.ReachedMidnight, 600f);
        }
        finally
        {
            clock.OnDuskWarning -= onWarn;
        }

        // Giao thua luon la 23:59: khong bao luc 18:30, chi bao 30 phut truoc 23:59
        Assert.That(warned, Is.EqualTo(new[] { "30@23:29" }));
    }

    [Test]
    public void HoldAtNightKeepsScreenBlackUntilReleased()
    {
        int fallenDay = 0;
        System.Action<int> onFallen = d =>
        {
            fallenDay = d;
            clock.HoldAtNight = true; // nhu HUD: mo bang tong ket
        };
        clock.OnNightFallen += onFallen;
        try
        {
            RunUntil(() => fallenDay != 0);
            // Bang tong ket dang mo: man den, van la ngay cu du thoi gian troi bao lau
            for (int i = 0; i < 100; i++)
                clock.Tick(0.5f);
            Assert.That(fallenDay, Is.EqualTo(28));
            Assert.That(clock.Day, Is.EqualTo(28));
            Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Sleep));
            Assert.That(clock.SleepFade, Is.EqualTo(1f));

            clock.HoldAtNight = false; // nguoi choi bam phim
            RunUntil(() => clock.CurrentPhase == DayNightManager.Phase.Day, 10f);
            Assert.That(clock.Day, Is.EqualTo(29));
        }
        finally
        {
            clock.OnNightFallen -= onFallen;
        }
    }

    [Test]
    public void ClockHoldsAtDuskWhenAutoAdvanceOff()
    {
        clock.AutoAdvanceDay = false;
        for (int i = 0; i < 2000; i++)
            clock.Tick(1f);

        Assert.That(clock.Day, Is.EqualTo(28));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("21:00"));
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day));
    }

    [Test]
    public void UnfinishedQuestsCanBeDoneUntilMidnightThenFail()
    {
        var done = Quest("test_dn_done");
        var left = Quest("test_dn_left");
        Finish(done);
        quests.StartQuest(left);

        clock.SetTime(30, 10f * 60f);
        clock.StartNewYearsEveNow();

        // Vao dem giao thua: viec con dang lam van lam tiep duoc, dong ho chay thuong
        Assert.That(quests.GetState(left.id), Is.EqualTo(QuestState.Active));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("19:00"));
        clock.Tick(90f);
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("20:00"), "Con viec: 1 gio game = 90 giay that");

        // Toi giao thua (23:59) ma chua xong -> that bai
        RunUntil(() => clock.ReachedMidnight);
        Assert.That(quests.GetState(left.id), Is.EqualTo(QuestState.Failed));
        Assert.That(quests.GetState(done.id), Is.EqualTo(QuestState.Completed));
    }

    [Test]
    public void AllWorkDoneSkipsStraightToMidnight()
    {
        bool midnight = false;
        clock.OnMidnight += () => midnight = true;

        Finish(Quest("test_dn_28"));
        Finish(Quest("test_dn_29"));
        DropRealQuests();
        clock.SetTime(30, 10f * 60f);
        Finish(Quest("test_dn_30"));   // xong viec cuoi cung cua Tet

        // 30 Tet khong het ngay som: dong ho chay thuong qua 19:00 (giao thua) toi 21:00...
        RunUntil(() => clock.Minutes >= 21f * 60f, 1100f);
        Assert.That(clock.IsNewYearsEve, Is.True);
        Assert.That(midnight, Is.False);
        // ...roi tua thang toi 23:59, chi mat vai giay that
        RunUntil(() => midnight, 10f);
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("23:59"));
    }

    [Test]
    public void OptionalQuestDoesNotBlockEveFastForward()
    {
        Finish(Quest("test_dn_28"));
        Finish(Quest("test_dn_29"));
        Finish(Quest("test_dn_30"));
        DropRealQuests();
        var side = Quest("test_dn_side");
        side.optional = true;
        quests.StartQuest(side);

        Assert.That(clock.IsAllWorkDone(), Is.True, "Nhiem vu phu dang lam khong tinh la con viec");
    }

    [Test]
    public void FinishingLastQuestDuringEveFastForwardsToMidnight()
    {
        Finish(Quest("test_dn_28"));
        Finish(Quest("test_dn_29"));
        var last = Quest("test_dn_30");
        quests.StartQuest(last);
        DropRealQuests();

        clock.SetTime(30, 10f * 60f);
        clock.StartNewYearsEveNow();
        clock.Tick(10f);
        Assert.That(clock.ReachedMidnight, Is.False, "Con viec -> chua toi giao thua");

        quests.Report(ObjectiveType.Custom, last.id + "_done");
        Assert.That(quests.IsCompleted(last.id), Is.True);

        // Xong truoc 21:00: van chay thuong toi 21:00 roi moi tua
        clock.Tick(30f);
        Assert.That(clock.ReachedMidnight, Is.False, "Chua toi 21:00 -> chua tua");
        RunUntil(() => clock.Minutes >= 21f * 60f, 300f);
        RunUntil(() => clock.ReachedMidnight, 10f);
        Assert.That(quests.GetState(last.id), Is.EqualTo(QuestState.Completed));
    }

    [Test]
    public void SetTimePastDuskIsNotPulledBack()
    {
        clock.AutoAdvanceDay = false;
        clock.SetTime(28, 21f * 60f);
        clock.Tick(1f);
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("21:00"));
    }

    [Test]
    public void FinishingMilestoneTurnsNightThenNextMorning()
    {
        int started = 0;
        clock.OnDayStarted += d => started = d;

        Finish(Quest("test_dn_28"));
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Dusk));

        RunUntil(() => clock.CurrentPhase == DayNightManager.Phase.Sleep, 30f);
        Assert.That(clock.IsNight, Is.True);

        RunUntil(() => clock.CurrentPhase == DayNightManager.Phase.Day, 30f);
        Assert.That(clock.Day, Is.EqualTo(29));
        Assert.That(started, Is.EqualTo(29));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("06:30"));
    }

    [Test]
    public void MilestoneDoneEarlyEndsDayAfterGraceNotAtDusk()
    {
        // Xong viec ngay 29 tu ngay 28: sang ngay 29 con choi them mot chut (khong toi ngay luc vua thuc day)...
        Finish(Quest("test_dn_29"));
        Finish(Quest("test_dn_28"));
        RunUntil(() => clock.Day == 29 && clock.CurrentPhase == DayNightManager.Phase.Day, 60f);

        clock.Tick(clock.DoneDayGraceSeconds - 1f);
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day), "Con trong thoi gian cho");

        // ...roi troi toi luon, khong bat nguoi choi dung cho ~22 phut toi 21:00
        clock.Tick(1.5f);
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Dusk));
        RunUntil(() => clock.Day == 30 && clock.CurrentPhase == DayNightManager.Phase.Day, 30f);
    }

    [Test]
    public void Day30DoesNotEndEarlyWhenMilestoneDone()
    {
        Finish(Quest("test_dn_30"));
        clock.SetTime(30, 8f * 60f);
        for (int i = 0; i < 120; i++)
            clock.Tick(1f);

        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day), "30 Tet: doi toi dem giao thua, khong toi som");
        Assert.That(clock.Day, Is.EqualTo(30));
    }

    [Test]
    public void LoadingDayWhoseWorkIsDoneAlsoEndsAfterGrace()
    {
        Finish(Quest("test_dn_29"));
        clock.LoadSaveData(new DayNightSaveData { day = 29, minutes = 8f * 60f });

        RunUntil(() => clock.CurrentPhase == DayNightManager.Phase.Dusk, clock.DoneDayGraceSeconds + 1f);
        Assert.That(clock.Day, Is.EqualTo(29));
    }

    [Test]
    public void UnfinishedDayStillRunsToDusk()
    {
        // Viec hom nay chua xong: khong bi tat ngay som
        quests.StartQuest(Quest("test_dn_28"));
        for (int i = 0; i < 100; i++)
            clock.Tick(1f);
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day));
        Assert.That(clock.Day, Is.EqualTo(28));
    }

    [Test]
    public void Day30EndsInNewYearsEveAndMidnight()
    {
        bool eve = false, midnight = false;
        clock.OnNewYearsEve += () => eve = true;
        clock.OnMidnight += () => midnight = true;

        clock.SetTime(30, 10f * 60f);
        Finish(Quest("test_dn_30"));
        RunUntil(() => clock.IsNewYearsEve, 900f);
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("19:00"));

        Assert.That(eve, Is.True);
        Assert.That(clock.Day, Is.EqualTo(30));
        Assert.That(clock.IsNight, Is.True);

        RunUntil(() => midnight);
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("23:59"));
        Assert.That(clock.Day, Is.EqualTo(30), "Khong co ngay 31");
    }

    [Test]
    public void ManualSleepWhenAutoAdvanceOff()
    {
        clock.AutoAdvanceDay = false;
        Finish(Quest("test_dn_28"));
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Day));

        Assert.That(clock.Sleep(), Is.True);
        RunUntil(() => clock.Day == 29 && clock.CurrentPhase == DayNightManager.Phase.Day, 60f);
    }

    [Test]
    public void SaveDataRoundTrip()
    {
        clock.SetTime(29, 14f * 60f + 15f);
        var data = JsonUtility.FromJson<DayNightSaveData>(JsonUtility.ToJson(clock.CreateSaveData()));

        clock.ResetToStart();
        clock.LoadSaveData(data);

        Assert.That(clock.Day, Is.EqualTo(29));
        Assert.That(DayNightManager.ClockLabel(clock.Minutes), Is.EqualTo("14:15"));
    }

    [Test]
    public void SavingDuringTransitionStoresNextMorning()
    {
        Finish(Quest("test_dn_28"));
        clock.Tick(0.5f);
        Assert.That(clock.CurrentPhase, Is.EqualTo(DayNightManager.Phase.Dusk));

        var data = clock.CreateSaveData();
        Assert.That(data.day, Is.EqualTo(29));
        Assert.That(DayNightManager.ClockLabel(data.minutes), Is.EqualTo("06:30"));
    }

    [Test]
    public void InvalidSaveFallsBackToStart()
    {
        clock.SetTime(30, 600f);
        clock.LoadSaveData(new DayNightSaveData { day = 31, minutes = 100f });
        Assert.That(clock.Day, Is.EqualTo(28));
    }

    [Test]
    public void NightFactorFollowsSun()
    {
        Assert.That(DayNightManager.NightFactorAt(12f * 60f), Is.EqualTo(0f).Within(0.001f));
        Assert.That(DayNightManager.NightFactorAt(0f), Is.EqualTo(1f).Within(0.001f));
        Assert.That(DayNightManager.NightFactorAt(18f * 60f), Is.EqualTo(0.5f).Within(0.05f));
    }

    [Test]
    public void DefaultMilestonesUseRealQuests()
    {
        foreach (var milestone in DayNightManager.DefaultMilestones())
            foreach (var id in milestone.requiredQuestIds)
                Assert.That(QuestDatabase.Get(id), Is.Not.Null, "Thieu quest '" + id + "' cho ngay " + milestone.day);
    }
}
