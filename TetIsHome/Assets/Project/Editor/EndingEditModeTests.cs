using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class EndingEditModeTests
{
    private readonly List<QuestData> created = new List<QuestData>();
    private QuestManager quests;
    private VillageTrustManager trust;
    private DayNightManager clock;
    private EndingManager ending;

    private QuestData Quest(string id, int reward = 0, int penalty = 0)
    {
        var quest = ScriptableObject.CreateInstance<QuestData>();
        quest.id = id;
        quest.title = id;
        quest.trustReward = reward;
        quest.trustPenalty = penalty;
        quest.objectives = new List<QuestObjective>
        {
            new QuestObjective { type = ObjectiveType.Custom, targetId = id + "_done", amount = 1 }
        };
        created.Add(quest);
        QuestDatabase.Register(quest);
        return quest;
    }

    private void SetTrust(int value)
    {
        trust.Add(value - trust.Value, "test");
        Assert.That(trust.Value, Is.EqualTo(value));
    }

    [SetUp]
    public void SetUp()
    {
        quests = QuestManager.Instance;
        quests.ResetAll();
        trust = VillageTrustManager.Instance;
        trust.HookQuests();
        trust.ResetToStart();
        clock = DayNightManager.Instance;
        clock.HookQuests();
        clock.ResetToStart();
        ending = EndingManager.Instance;
        ending.HookDayNight();
        EndingManager.ResetForNewGame();
    }

    [TearDown]
    public void TearDown()
    {
        EndingManager.ResetForNewGame();
        quests.ResetAll();
        trust.ResetToStart();
        clock.ResetToStart();
        foreach (var quest in created)
        {
            QuestDatabase.Unregister(quest.id);
            Object.DestroyImmediate(quest);
        }
        created.Clear();
    }

    [Test]
    public void TrustThresholdsPickEndingLikeScript()
    {
        // Kich ban muc 17: >= 80 -> A, 50-79 -> B, < 50 -> C
        Assert.That(EndingManager.EndingFor(100), Is.EqualTo(EndingType.A));
        Assert.That(EndingManager.EndingFor(80), Is.EqualTo(EndingType.A));
        Assert.That(EndingManager.EndingFor(79), Is.EqualTo(EndingType.B));
        Assert.That(EndingManager.EndingFor(50), Is.EqualTo(EndingType.B));
        Assert.That(EndingManager.EndingFor(49), Is.EqualTo(EndingType.C));
        Assert.That(EndingManager.EndingFor(0), Is.EqualTo(EndingType.C));
    }

    [Test]
    public void EveryEndingHasContent()
    {
        foreach (EndingType type in System.Enum.GetValues(typeof(EndingType)))
        {
            var def = EndingContent.For(type);
            Assert.That(def.type, Is.EqualTo(type));
            Assert.That(def.title, Is.Not.Empty);
            Assert.That(def.beats, Is.Not.Empty);
            Assert.That(def.message, Is.Not.Empty);
        }

        Assert.That(EndingContent.For(EndingType.A).fireworks, Is.True);
        Assert.That(EndingContent.For(EndingType.A).dialogue, Has.Length.EqualTo(2));
    }

    [Test]
    public void TriggerUsesCurrentTrustAndRunsOnce()
    {
        SetTrust(85);
        Assert.That(ending.TriggerEnding(), Is.True);
        Assert.That(ending.Result.ending, Is.EqualTo(EndingType.A));
        Assert.That(ending.Result.trust, Is.EqualTo(85));
        Assert.That(ending.Result.seen, Does.Contain(EndingType.A));

        // Goi lai (vd khu 13 va 23:59 cung luc) khong chay lan hai
        SetTrust(20);
        Assert.That(ending.TriggerEnding(), Is.False);
        Assert.That(ending.Result.ending, Is.EqualTo(EndingType.A));
    }

    [Test]
    public void UnfinishedQuestsFailBeforeTrustIsCounted()
    {
        // 50 diem, mot viec dang lam (phat 5): chot thanh that bai -> 45 -> ket thuc C
        var quest = Quest("test_end_unfinished", penalty: 5);
        quests.StartQuest(quest);
        Assert.That(trust.Value, Is.EqualTo(50));

        ending.TriggerEnding();

        Assert.That(quests.GetState(quest.id), Is.EqualTo(QuestState.Failed));
        Assert.That(ending.Result.trust, Is.EqualTo(45));
        Assert.That(ending.Result.ending, Is.EqualTo(EndingType.C));
        Assert.That(ending.Result.questsFailed, Is.EqualTo(1));
    }

    [Test]
    public void CountsCompletedQuests()
    {
        var done = Quest("test_end_done", reward: 10);
        quests.StartQuest(done);
        quests.Report(ObjectiveType.Custom, done.id + "_done");
        Assert.That(quests.IsCompleted(done.id), Is.True);

        ending.TriggerEnding();

        Assert.That(ending.Result.questsCompleted, Is.EqualTo(1));
        Assert.That(ending.Result.trust, Is.EqualTo(60));
        Assert.That(ending.Result.ending, Is.EqualTo(EndingType.B));
    }

    [Test]
    public void MidnightOfNewYearsEveTriggersEnding()
    {
        clock.StartNewYearsEveNow();
        Assert.That(ending.HasTriggered, Is.False);

        for (int i = 0; i < 20000 && !clock.ReachedMidnight; i++)
            clock.Tick(0.5f);

        Assert.That(clock.ReachedMidnight, Is.True);
        Assert.That(ending.HasTriggered, Is.True);
        Assert.That(ending.Result.ending, Is.EqualTo(EndingType.B));
    }

    [Test]
    public void FinalDefenseHoldsEndingUntilTriggered()
    {
        EndingManager.HoldForFinalDefense();
        clock.StartNewYearsEveNow();
        for (int i = 0; i < 20000 && !clock.ReachedMidnight; i++)
            clock.Tick(0.5f);

        Assert.That(ending.HasTriggered, Is.False, "Dang danh khu 13 thi 23:59 khong tu ket thuc");

        Assert.That(ending.TriggerEnding(), Is.True);
        Assert.That(EndingManager.IsHeldForFinalDefense, Is.False);
    }

    [Test]
    public void NewGameForgetsResult()
    {
        ending.TriggerEnding();
        EndingManager.ResetForNewGame();

        Assert.That(ending.HasTriggered, Is.False);
        Assert.That(ending.Result, Is.Null);
    }
}
