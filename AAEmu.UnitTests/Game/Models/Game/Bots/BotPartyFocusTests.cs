using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotPartyFocusTests
{
    private static readonly BotPartySituation s_idle = new(null, 0, null, null, null, true, true, 5);

    /// <summary>The values that are always there for a subject, everything else can be missing</summary>
    private static Dictionary<string, string> Slots(BotPartySubject subject)
    {
        var slots = new Dictionary<string, string> { ["lead"] = "Anna" };
        string[] more = subject switch
        {
            BotPartySubject.Supplies => ["name"],
            BotPartySubject.Boss => ["foe"],
            BotPartySubject.Hunt => ["quest", "prey", "left"],
            BotPartySubject.Collect => ["quest", "prize", "left"],
            BotPartySubject.HandIn => ["quest"],
            BotPartySubject.Camp => ["count", "foe"],
            BotPartySubject.Next => ["mob"],
            _ => []
        };
        foreach (var key in more)
            slots[key] = "x";
        return slots;
    }

    [Test]
    public async Task Talk_EverySubject_CanBeSaidWithoutTankAndHealer()
    {
        foreach (var subject in Enum.GetValues<BotPartySubject>())
        {
            var threads = BotPartyFocusLines.Talk[subject];
            var slots = Slots(subject);
            await Assert.That(threads.Count(thread => BotChatLines.TryFill(thread.Opener, slots, out _))).IsGreaterThanOrEqualTo(2);
            foreach (var thread in threads)
                await Assert.That(thread.Answers.Any(answer => BotChatLines.TryFill(answer, slots, out _))).IsTrue();
        }
    }

    [Test]
    public async Task Lines_AllTables_UseOnlyKnownSlots()
    {
        string[] keys = ["lead", "name", "mob", "foe", "count", "quest", "prey", "prize", "left", "tank", "healer"];
        var talk = keys.ToDictionary(key => key, _ => "x");
        foreach (var line in BotPartyFocusLines.Talk.Values.SelectMany(threads => threads).SelectMany(thread => thread.Answers.Prepend(thread.Opener)))
            await Assert.That(BotChatLines.TryFill(line, talk, out _)).IsTrue();

        var answers = new Dictionary<string, string> { ["name"] = "Anna", ["role"] = "tank" };
        foreach (var line in BotPartyFocusLines.Joined.Concat(BotPartyFocusLines.Replies.Values.SelectMany(lines => lines)).Concat(BotPartyFocusLines.Unsure).Concat(BotPartyFocusLines.Busy))
            await Assert.That(BotChatLines.TryFill(line, answers, out _)).IsTrue();
    }

    [Test]
    public async Task Replies_LaughOrNothingInParticular_GetNoAnswer()
    {
        await Assert.That(BotPartyFocusLines.Replies.ContainsKey(BotChatTopic.None)).IsFalse();
        await Assert.That(BotPartyFocusLines.Replies.ContainsKey(BotChatTopic.Laugh)).IsFalse();
    }

    [Test]
    public async Task Subjects_GroupStandsAround_HasNothingToSay()
    {
        await Assert.That(BotPartyFocusRules.Subjects(s_idle)).IsEmpty();
        await Assert.That(BotPartyFocusRules.Subjects(s_idle with { Weary = "Anna", HasHealer = false, HasTank = false })).IsEmpty();
    }

    [Test]
    public async Task Subjects_QuestAndBossAround_AreBothNamed()
    {
        var subjects = BotPartyFocusRules.Subjects(s_idle with { Foe = "Ogre", Crowd = 2, HasTank = false, Quest = new BotPartyQuest("Q", "Boar", null, 3) });

        await Assert.That(subjects.SequenceEqual([BotPartySubject.Boss, BotPartySubject.Hunt, BotPartySubject.NoTank])).IsTrue();
    }

    [Test]
    [Arguments("Boar", null, 3, BotPartySubject.Hunt)]
    [Arguments(null, "Tusk", 3, BotPartySubject.Collect)]
    [Arguments(null, null, 0, BotPartySubject.HandIn)]
    public async Task Subjects_Quest_IsAboutWhatIsLeft(string prey, string prize, int left, BotPartySubject expected)
    {
        await Assert.That(BotPartyFocusRules.Subjects(s_idle with { Quest = new BotPartyQuest("Q", prey, prize, left) }).Single()).IsEqualTo(expected);
    }

    [Test]
    public async Task Pick_SomebodyIsWeary_ComesFirstButNotTwice()
    {
        BotPartySubject[] subjects = [BotPartySubject.Supplies, BotPartySubject.Next];

        for (var seed = 0; seed < 10; seed++)
        {
            await Assert.That(BotPartyFocusRules.Pick(subjects, BotPartySubject.Next, new Random(seed))).IsEqualTo(BotPartySubject.Supplies);
            await Assert.That(BotPartyFocusRules.Pick(subjects, BotPartySubject.Supplies, new Random(seed))).IsEqualTo(BotPartySubject.Next);
        }

        await Assert.That(BotPartyFocusRules.Pick([], null, new Random(1))).IsNull();
    }

    [Test]
    [Arguments(BotChatEvent.TradeDone, true)]
    [Arguments(BotChatEvent.BossDown, true)]
    [Arguments(BotChatEvent.RideWait, false)]
    [Arguments(BotChatEvent.SongStarted, false)]
    [Arguments(BotChatEvent.GoalReached, false)]
    public async Task MaySpeakOf_Event_OnlyWhatTheGroupDoes(BotChatEvent what, bool expected)
    {
        await Assert.That(BotPartyFocusRules.MaySpeakOf(what)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, true, true, true)]
    [Arguments(true, true, false, false)]
    [Arguments(true, false, true, null)]
    [Arguments(false, true, true, null)]
    public async Task CompanyRides_FollowsAPlayer_DoesWhatThePlayerDoes(bool enabled, bool followsPlayer, bool playerRides, bool? expected)
    {
        await Assert.That(BotRider.CompanyRides(enabled, followsPlayer, playerRides)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, 0f, true)]
    [Arguments(false, 90f, false)]
    [Arguments(null, 90f, true)]
    [Arguments(null, 10f, false)]
    public async Task ShouldStayMounted_WithAndWithoutCompany_FollowsCompanyFirst(bool? company, float remaining, bool expected)
    {
        await Assert.That(BotRider.ShouldStayMounted(company, remaining)).IsEqualTo(expected);
    }

    [Test]
    public async Task CatchUpSpeed_FurtherBehind_IsFasterUpToALimit()
    {
        await Assert.That(BotRider.CatchUpSpeed(10f, 3f)).IsEqualTo(10f);
        await Assert.That(BotRider.CatchUpSpeed(10f, 18f)).IsEqualTo(15f);
        await Assert.That(BotRider.CatchUpSpeed(10f, 90f)).IsEqualTo(18f);
    }

    [Test]
    [Arguments(NpcGradeType.BossS, true)]
    [Arguments(NpcGradeType.Strong, false)]
    public async Task IsBoss_Grade_TellsBossesApart(NpcGradeType grade, bool expected)
    {
        await Assert.That(BotPartyFocusRules.IsBoss(grade)).IsEqualTo(expected);
    }
}
