using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.Units;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Managers;

[NotInParallel]
public class TeamLeaderOffersTests
{
    private static readonly DateTime s_now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
    private readonly List<string> _packets = [];

    [Test]
    [Arguments(0, 50, 55, 30, TeamLeaderOfferReason.LeadershipPoint)]
    [Arguments(50, 0, 30, 55, TeamLeaderOfferReason.None)]
    [Arguments(10, 10, 30, 31, TeamLeaderOfferReason.Level)]
    [Arguments(10, 10, 30, 30, TeamLeaderOfferReason.None)]
    public async Task Compare_LeadershipComesBeforeLevel(int ownerPoints, int points, int ownerLevel, int level, TeamLeaderOfferReason expected)
    {
        var owner = NewMember(1, ownerPoints, (byte)ownerLevel);
        var candidate = NewMember(2, points, (byte)level);

        await Assert.That(TeamLeaderOffers.Compare(owner, candidate)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, true, 2u, "1:SCTeamAskHandOverOwnerPacket 2:SCTeamAskAcceptOwnerOfferPacket 1:SCTeamHandOverOwnerOfferResultPacket 2:SCTeamHandOverOwnerOfferResultPacket")]
    [Arguments(true, false, 1u, "1:SCTeamAskHandOverOwnerPacket 2:SCTeamAskAcceptOwnerOfferPacket 1:SCTeamHandOverOwnerOfferResultPacket 2:SCTeamHandOverOwnerOfferResultPacket")]
    [Arguments(false, true, 1u, "1:SCTeamAskHandOverOwnerPacket")]
    public async Task Answer_BothMustAgree(bool ownerAgrees, bool candidateAgrees, uint leader, string packets)
    {
        var (manager, team, owner, candidate) = MakeRaid();

        manager.LeaderOffers.OnJoined(team, candidate, s_now);
        manager.LeaderOffers.Answer(owner, team.Id, 2, ownerAgrees, true, s_now);
        manager.LeaderOffers.Answer(candidate, team.Id, 2, candidateAgrees, false, s_now);

        await Assert.That(team.OwnerId).IsEqualTo(leader);
        await Assert.That(string.Join(" ", _packets.Where(name => name.Contains("Owner") && !name.Contains("OwnerChanged")))).IsEqualTo(packets);
    }

    [Test]
    public async Task Answer_OutOfTurnOrTooLate_ChangesNothing()
    {
        var (manager, team, owner, candidate) = MakeRaid();
        manager.LeaderOffers.OnJoined(team, candidate, s_now);

        manager.LeaderOffers.Answer(candidate, team.Id, 2, true, false, s_now);
        manager.LeaderOffers.Answer(candidate, team.Id, 2, true, true, s_now);
        manager.LeaderOffers.Answer(owner, team.Id, 2, true, true, s_now + TeamLeaderOffers.Lifetime);
        manager.LeaderOffers.Answer(candidate, team.Id, 2, true, false, s_now + TeamLeaderOffers.Lifetime);

        await Assert.That(team.OwnerId).IsEqualTo(1u);
    }

    [Test]
    public async Task OnJoined_PartyOrBot_AsksNobody()
    {
        var (manager, team, _, candidate) = MakeRaid();
        team.IsParty = true;
        manager.LeaderOffers.OnJoined(team, candidate, s_now);
        team.IsParty = false;
        candidate.AccountId = ulong.MaxValue;
        manager.LeaderOffers.OnJoined(team, candidate, s_now);

        await Assert.That(_packets.Any(name => name.Contains("Owner"))).IsFalse();
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task ReadAnswer_BothIdLengths_GiveTheSame(bool longIds)
    {
        var stream = new PacketStream().Write(7u);
        foreach (var id in new[] { 1u, 2u })
        {
            if (longIds)
                stream.Write((ulong)id);
            else
                stream.Write(id);
        }

        stream.Write((sbyte)3).Write(true);

        await Assert.That(TeamLeaderOffers.ReadAnswer(new PacketStream(stream.GetBytes()))).IsEqualTo((7u, 2u, true));
    }

    private (TeamManager Manager, Team Team, Character Owner, Character Candidate) MakeRaid()
    {
        var chat = Mock.Of<IChatManager>();
        chat.GetPartyChat(Arg.Any<Team>(), Arg.Any<Character>()).Returns(new ChatChannel { ChatType = ChatType.Party });
        var ids = Mock.Of<ITeamIdManager>();
        ids.GetNextId().Returns(9u);
        var manager = new TeamManager(Mock.Of<IWorldManager>().Object, chat.Object, ids.Object);
        var (owner, candidate) = (NewMember(1, 0, 50), NewMember(2, 50, 50));
        manager.CreateSoloTeam(owner, true);
        var team = manager.GetActiveTeamByUnit(1);
        team.IsParty = false;
        team.AddMember(candidate);
        return (manager, team, owner, candidate);
    }

    private Character NewMember(uint id, int leadership, byte level)
    {
        var member = new Character(new UnitCustomModelParams()) { Id = id, Name = $"Member{id}", LeadershipPoint = leadership, Level = level };
        member.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = packet => _packets.Add($"{id}:{packet.GetType().Name}") });
        SingletonScope.SetField(member, "_isOnline", true);
        return member;
    }
}
