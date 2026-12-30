using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotGroupCallTests
{
    private static readonly IReadOnlyList<BotCallZone> s_zones =
    [
        new(1, "Gweonid Forest", false), new(2, "Marianople", false), new(8, "Two Crowns", false), new(18, "White Arden", false), new(20, "Cinderstone Moor", false),
        new(22, "Halcyona", false), new(25, "Silent Forest", false), new(28, "The Wastes", false), new(39, "Halcyona Gulf", false), new(46, "Hadir Farm", true),
        new(50, "Sharpwind Mines", true), new(57, "Golden Ruins", false), new(61, "Diamond Shores", false), new(83, "Greater Hadir Farm", true),
        new(98, "Queen's Chamber", false)
    ];

    private static BotGroupCall Read(string message, bool isGroupChannel = true) => BotGroupCallRules.Read(message, isGroupChannel, s_zones);

    [Test]
    [Arguments("lfm (looking for more) players to pvp in cinderstone", BotGroupActivity.Pvp, 20u, false)]
    [Arguments("lfm players to pvp in cinderstone", BotGroupActivity.Pvp, 20u, false)]
    [Arguments("forming pvp raid in cinderstone", BotGroupActivity.Pvp, 20u, true)]
    [Arguments("Forming PvP raid in Cinderstone Moor!", BotGroupActivity.Pvp, 20u, true)]
    [Arguments("anyone for pvp in cinder?", BotGroupActivity.Pvp, 20u, false)]
    [Arguments("who wants to gank in halcyona", BotGroupActivity.Pvp, 22u, false)]
    [Arguments("pvp raid cinderstone, join us", BotGroupActivity.Pvp, 20u, true)]
    [Arguments("LFM greater hadir farm", BotGroupActivity.Dungeon, 83u, false)]
    [Arguments("lfm hadir", BotGroupActivity.Dungeon, 46u, false)]
    [Arguments("lf2m sharpwind", BotGroupActivity.Dungeon, 50u, false)]
    [Arguments("lfm crimson rift", BotGroupActivity.Rift, 0u, false)]
    [Arguments("need people for questing in two crowns", BotGroupActivity.Hunt, 8u, false)]
    [Arguments("lfm", BotGroupActivity.Any, 0u, false)]
    [Arguments("lfm queens chamber", BotGroupActivity.Any, 98u, false)]
    public async Task Read_PlayerCallsForOthers_KnowsWhatAndWhere(string message, BotGroupActivity activity, uint zone, bool isRaid)
    {
        var call = Read(message);

        await Assert.That(call).IsNotNull();
        await Assert.That(call.IsOwn).IsTrue();
        await Assert.That(call.Activity).IsEqualTo(activity);
        await Assert.That(call.Zone?.GroupId ?? 0).IsEqualTo(zone);
        await Assert.That(call.IsRaid).IsEqualTo(isRaid);
    }

    [Test]
    [Arguments("inv")]
    [Arguments("me")]
    [Arguments("inv me please")]
    [Arguments("can i join")]
    [Arguments("inv dps")]
    [Arguments("where is cinderstone")]
    [Arguments("who won the pvp in cinderstone")]
    [Arguments("anyone know a good dungeon")]
    [Arguments("wts honor stuff, need gold")]
    [Arguments("our guild is looking for people, pvp and dungeons")]
    [Arguments("lol")]
    [Arguments("")]
    public async Task Read_AnswerOrOtherTalk_IsNoCall(string message)
    {
        await Assert.That(Read(message)).IsNull();
    }

    [Test]
    public async Task Read_AnswerThatNamesTheGoal_IsNotAnOwnCall()
    {
        await Assert.That(Read("inv me for the raid in cinderstone")?.IsOwn).IsFalse();
        await Assert.That(Read("lfg healer 50 hadir")?.IsOwn).IsFalse();
    }

    [Test]
    public async Task Read_OtherChannels_OnlyClearCallsCount()
    {
        await Assert.That(Read("lfm pvp cinderstone", false)).IsNotNull();
        await Assert.That(Read("forming pvp raid in cinderstone", false)).IsNotNull();
        await Assert.That(Read("anyone up for pvp in cinderstone", false)).IsNull();
        await Assert.That(Read("the raid in cinderstone is over", false)).IsNull();
    }

    [Test]
    public async Task Read_RolesAndNumbers_AreUnderstood()
    {
        await Assert.That(Read("lfm hadir, need healer and tank").Roles).IsEquivalentTo([BotRole.Healer, BotRole.Tank]);
        await Assert.That(Read("need heals for pvp in cinderstone").Roles).IsEquivalentTo([BotRole.Healer]);
        await Assert.That(Read("lf3m cinderstone").Asked).IsEqualTo(3);
        await Assert.That(Read("need 2 more for cinderstone").Asked).IsEqualTo(2);
        await Assert.That(Read("lfm cinderstone in 10 min, level 50").Asked).IsEqualTo(0);
        // Whoever looks for a group says what they are themselves
        await Assert.That(Read("lfg healer 50 hadir").Roles).IsEmpty();
    }

    [Test]
    [Arguments("golden opportunity in the forest", 0u)]
    [Arguments("ruins", 0u)]
    [Arguments("golden ruins", 57u)]
    [Arguments("the wastes", 28u)]
    [Arguments("arden", 18u)]
    [Arguments("halcyona gulf", 39u)]
    [Arguments("halcyona", 22u)]
    [Arguments("cind", 0u)]
    public async Task FindZone_FullNameOrDistinctPart_FindsTheZone(string text, uint expected)
    {
        await Assert.That(BotGroupCallRules.FindZone(text.Split(' '), s_zones)?.GroupId ?? 0).IsEqualTo(expected);
    }

    [Test]
    [Arguments("lfm pvp", 0, false, 4)]
    [Arguments("lfm pvp", 3, false, 2)]
    [Arguments("lfm pvp", 5, false, 0)]
    [Arguments("forming pvp raid", 5, false, 8)]
    [Arguments("lfm pvp", 20, true, 8)]
    [Arguments("lfm pvp", 48, true, 2)]
    [Arguments("lf2m pvp", 1, false, 2)]
    public async Task Wanted_RoomInTheGroup_IsFilled(string message, int members, bool isTeamRaid, int expected)
    {
        await Assert.That(BotGroupCallRules.Wanted(Read(message), members, isTeamRaid, 8)).IsEqualTo(expected);
    }

    private static readonly (BotRole Role, int Level, float Distance)[] s_candidates =
    [
        (BotRole.Damage, 50, 100f), (BotRole.Damage, 50, 50f), (BotRole.Healer, 44, 900f), (BotRole.Damage, 45, 10f), (BotRole.Tank, 55, 5000f)
    ];

    private static readonly HashSet<BotRole> s_none = [];

    [Test]
    public async Task Pick_GroupWithoutHealerAndTank_TheyComeFirst()
    {
        await Assert.That(string.Join(",", BotGroupCallRules.Pick(s_candidates, 50, s_none, s_none, 3))).IsEqualTo("2,4,1");
        await Assert.That(string.Join(",", BotGroupCallRules.Pick(s_candidates, 50, s_none, new HashSet<BotRole> { BotRole.Healer, BotRole.Tank }, 3))).IsEqualTo("1,0,3");
    }

    [Test]
    public async Task Pick_PlayerAsksForARole_NobodyElseAnswers()
    {
        await Assert.That(string.Join(",", BotGroupCallRules.Pick(s_candidates, 50, new HashSet<BotRole> { BotRole.Healer }, s_none, 5))).IsEqualTo("2");
        await Assert.That(BotGroupCallRules.Pick(s_candidates, 50, s_none, s_none, 0)).IsEmpty();
        await Assert.That(BotGroupCallRules.Pick(s_candidates, 50, s_none, s_none, 50).Distinct().Count()).IsEqualTo(5);
    }

    [Test]
    [Arguments(20u, 5u, 5000f, true)]
    [Arguments(20u, 20u, 5000f, false)]
    [Arguments(20u, 5u, 80f, false)]
    [Arguments(0u, 5u, 5000f, false)]
    public async Task GoesAhead_PlayerNotInTheZoneYet_BotWaitsThere(uint callZone, uint playerZone, float distance, bool expected)
    {
        await Assert.That(BotGroupCallRules.GoesAhead(callZone, playerZone, distance, 200f)).IsEqualTo(expected);
    }
}
