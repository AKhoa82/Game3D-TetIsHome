using System.Collections.Generic;
using NUnit.Framework;

/// <summary>Doan cot truyen (StoryDialogues): dung co trong bo nho, khong ghi file luu that.</summary>
public class StoryEditModeTests
{
    private QuestManager quests;
    private VillageTrustManager trust;
    private DayNightManager clock;

    [SetUp]
    public void SetUp()
    {
        StoryState.TestFlags = new HashSet<string>();
        quests = QuestManager.Instance;
        quests.ResetAll();
        trust = VillageTrustManager.Instance;
        trust.HookQuests();
        trust.ResetToStart();
        clock = DayNightManager.Instance;
        clock.ResetToStart();
    }

    [TearDown]
    public void TearDown()
    {
        StoryState.TestFlags = null;
        quests.ResetAll();
        trust.ResetToStart();
        clock.ResetToStart();
    }

    private static DialogueChoice ChoiceStarting(NpcDialogue d, string text)
    {
        foreach (var c in d.choices)
            if (c.text.StartsWith(text)) return c;
        Assert.Fail("Khong co lua chon: " + text);
        return null;
    }

    [Test]
    public void GrandmaMeetingThenBanyanThenNormalTalk()
    {
        var meet = StoryDialogues.Pick("ba");
        StringAssert.Contains("về rồi đó hả con", meet.lines[0].text);
        Assert.That(meet.choices.Count, Is.EqualTo(3));

        DialogueUI.ApplyChoice(ChoiceStarting(meet, "Con nhớ quê"));
        Assert.That(trust.Value, Is.EqualTo(50 + StoryDialogues.StoryTrust), "Lua chon tan tam +2");

        var banyan = StoryDialogues.Pick("ba");
        StringAssert.Contains("cây đa", banyan.lines[1].text);
        DialogueUI.ApplyChoice(ChoiceStarting(banyan, "Tại sao"));
        Assert.That(StoryDialogues.Pick("ba"), Is.Null, "Xem het chuyen thi ba noi thoai thuong");
    }

    [Test]
    public void TiredChoiceGivesNoTrustAndStoryIsOncePerChoiceKey()
    {
        var meet = StoryDialogues.Pick("ba");
        DialogueUI.ApplyChoice(ChoiceStarting(meet, "Con mệt quá"));
        Assert.That(trust.Value, Is.EqualTo(50));
        Assert.That(StoryState.Has("ba_gap"), Is.True);
    }

    [Test]
    public void StoryLinesNeverGetHelpOffer()
    {
        Assert.That(NpcHelpOffers.ChoicesFor("ba", "Bà", StoryDialogues.Pick("ba")), Is.Null);
    }

    [Test]
    public void OldFriendAppearsFrom29LeavesAfterTalkReturnsOnEve()
    {
        Assert.That(OldFriendPresence.ShouldBeHere(), Is.False, "28 Tet chua co Tung");
        clock.SetTime(29, 9f * 60f);
        Assert.That(OldFriendPresence.ShouldBeHere(), Is.True);

        var first = StoryDialogues.Pick(StoryDialogues.FriendId);
        StringAssert.Contains("còn gì để ở lại", first.lines[2].text);
        DialogueUI.ApplyChoice(ChoiceStarting(first, "Tao hiểu"));
        Assert.That(StoryState.Has("ban_cu_gap") && StoryState.Has("ban_cu_hieu"), Is.True);
        Assert.That(trust.Value, Is.EqualTo(50 + StoryDialogues.StoryTrust));
        Assert.That(OldFriendPresence.ShouldBeHere(), Is.False, "Noi xong thi bo di");

        clock.StartNewYearsEveNow();
        Assert.That(OldFriendPresence.ShouldBeHere(), Is.True, "Dem giao thua quay lai san dinh");
        var eve = StoryDialogues.Pick(StoryDialogues.FriendId);
        StringAssert.Contains("mày nói mày hiểu", eve.lines[1].text);
        Assert.That(eve.choices.Count, Is.EqualTo(3));
    }

    [Test]
    public void ThirdChildSaysFamilyHasNoMoneyForTetUntilGivenLuckyMoney()
    {
        Assert.That(StoryDialogues.Pick("be_ti"), Is.Null, "Chua co viec li xi");
        quests.StartQuest(QuestManager.LuckyMoneyQuestId);
        var ti = StoryDialogues.Pick("be_ti");
        StringAssert.Contains("không có tiền mua Tết", ti.lines[0].text);
        Assert.That(ti.questId, Is.EqualTo(QuestManager.LuckyMoneyQuestId), "Van la luc dang lam li xi");
        StringAssert.Contains("Bố mẹ em", StoryDialogues.Pick("be_bi").lines[0].text);
    }

    [Test]
    public void OldFriendQuestIsOptionalFromDay29()
    {
        var quest = QuestDatabase.Get(StoryDialogues.FriendQuestId);
        Assert.That(quest, Is.Not.Null);
        Assert.That(quest.optional, Is.True);
        Assert.That(quest.availableFromDay, Is.EqualTo(29));
        Assert.That(quest.objectives[0].targetId, Is.EqualTo(StoryDialogues.FriendId));
    }
}
