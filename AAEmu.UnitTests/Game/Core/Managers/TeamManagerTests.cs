using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class TeamManagerTests
{
    [Test]
    public async Task Constructor_DoesNotCallDeps()
    {
        var mockWorld = Mock.Of<IWorldManager>();
        var mockChat = Mock.Of<IChatManager>();
        var mockTeamId = Mock.Of<ITeamIdManager>();
        var manager = new TeamManager(mockWorld.Object, mockChat.Object, mockTeamId.Object);

        await Assert.That(manager).IsNotNull();
        Mock.VerifyNoOtherCalls(mockWorld);
        Mock.VerifyNoOtherCalls(mockChat);
        Mock.VerifyNoOtherCalls(mockTeamId);
    }

    [Test]
    public async Task ReplyToJoinTeam_PartyAlreadyExists_NewMemberHearsPartyChat()
    {
        var channel = new ChatChannel { ChatType = ChatType.Party };
        var mockChat = Mock.Of<IChatManager>();
        mockChat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(channel);
        var manager = new TeamManager(Mock.Of<IWorldManager>().Object, mockChat.Object, Mock.Of<ITeamIdManager>().Object);
        var members = Enumerable.Range(1, 3).Select(id => new Character(new UnitCustomModelParams()) { Id = (uint)id, Name = $"Member{id}" }).ToArray();
        manager.CreateSoloTeam(members[0], true);
        var team = manager.GetActiveTeamByUnit(1);

        foreach (var member in members[1..])
        {
            manager.AskToJoin(members[0], member.Name, team.Id, true, member);
            manager.ReplyToJoinTeam(member, team.Id, true, 1, false, member.Name, false);
        }

        await Assert.That(string.Join(" ", channel.Members.Select(member => member.Name))).IsEqualTo("Member1 Member2 Member3");
    }

    [Test]
    [Arguments(2u, 0, true)]
    [Arguments(2u, 59, true)]
    [Arguments(2u, 61, false)]
    [Arguments(1u, 0, false)]
    public async Task BlocksInvite_OpenInvitation_OnlyInTimeAndFromSomebodyElse(uint earlierOwner, int secondsAgo, bool blocks)
    {
        var now = DateTime.UtcNow;
        var pending = new InvitationTemplate { Owner = NewMember(earlierOwner), Target = NewMember(3), Time = now.AddSeconds(-secondsAgo) };

        await Assert.That(TeamManager.BlocksInvite(pending, NewMember(1), now)).IsEqualTo(blocks);
        await Assert.That(TeamManager.BlocksInvite(null, NewMember(1), now)).IsFalse();
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task AskToJoin_AfterAnUnansweredInvite_WorksOnceTheTargetWasOffline(bool relogged, bool joins)
    {
        var mockChat = Mock.Of<IChatManager>();
        mockChat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(new ChatChannel { ChatType = ChatType.Party });
        var manager = new TeamManager(Mock.Of<IWorldManager>().Object, mockChat.Object, Mock.Of<ITeamIdManager>().Object);
        var (first, second, target) = (NewMember(1), NewMember(2), NewMember(3));
        manager.CreateSoloTeam(second, true);
        var team = manager.GetActiveTeamByUnit(2);
        manager.AskToJoin(first, target.Name, 0, true, target);
        if (relogged)
            manager.SetOffline(target);

        manager.AskToJoin(second, target.Name, team.Id, true, target);
        manager.ReplyToJoinTeam(target, team.Id, true, 2, !joins, target.Name, false);

        await Assert.That(manager.GetActiveTeamByUnit(3) == team).IsEqualTo(joins);
    }

    [Test]
    public async Task AskToJoin_TargetInAnotherTeam_LeavesItThere()
    {
        var mockChat = Mock.Of<IChatManager>();
        mockChat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(new ChatChannel { ChatType = ChatType.Party });
        var mockTeamId = Mock.Of<ITeamIdManager>();
        var next = 100u;
        mockTeamId.GetNextId().Returns(() => ++next);
        var manager = new TeamManager(Mock.Of<IWorldManager>().Object, mockChat.Object, mockTeamId.Object);
        var (owner, target) = (NewMember(1), NewMember(2));
        manager.CreateSoloTeam(owner, true);
        manager.CreateSoloTeam(target, true);
        var team = manager.GetActiveTeamByUnit(1);

        manager.AskToJoin(owner, target.Name, team.Id, true, target);
        manager.ReplyToJoinTeam(target, team.Id, true, 1, false, target.Name, false);

        await Assert.That(team.MembersCount()).IsEqualTo(1);
    }

    private static Character NewMember(uint id)
    {
        return new Character(new UnitCustomModelParams()) { Id = id, Name = $"Member{id}" };
    }

    [Test]
    [Arguments(1u, DiceBidRuleKind.AutoAccept, DiceBidRuleKind.AutoAccept)]
    [Arguments(1u, DiceBidRuleKind.AutoGiveUp, DiceBidRuleKind.AutoGiveUp)]
    [Arguments(1u, (DiceBidRuleKind)7, DiceBidRuleKind.Default)]
    [Arguments(2u, DiceBidRuleKind.AutoAccept, DiceBidRuleKind.Default)]
    public async Task ChangeDiceBidRule_MemberId_ChangesOnlyTheOwnRule(uint memberId, DiceBidRuleKind rule, DiceBidRuleKind expected)
    {
        var mockChat = Mock.Of<IChatManager>();
        mockChat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(new ChatChannel { ChatType = ChatType.Party });
        var mockTeamId = Mock.Of<ITeamIdManager>();
        mockTeamId.GetNextId().Returns(150u);
        var manager = new TeamManager(Mock.Of<IWorldManager>().Object, mockChat.Object, mockTeamId.Object);
        var leader = new Character(new UnitCustomModelParams()) { Id = 1, Name = "Leader" };
        manager.CreateSoloTeam(leader, true);
        var team = manager.GetActiveTeamByUnit(1);
        team.AddMember(new Character(new UnitCustomModelParams()) { Id = 2, Name = "Member" });

        manager.ChangeDiceBidRule(leader, team.Id, memberId, rule);

        await Assert.That(team.GetDiceBidRule(1)).IsEqualTo(expected);
        await Assert.That(team.GetDiceBidRule(2)).IsEqualTo(DiceBidRuleKind.Default);
    }
}
