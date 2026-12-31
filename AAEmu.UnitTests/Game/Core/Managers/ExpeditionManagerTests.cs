using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class ExpeditionManagerTests
{
    [Test]
    public async Task CharacterGamePointsWritesTheCurrentMembersContribution()
    {
        var expedition = new Expedition();
        var member = new ExpeditionMember { CharacterId = 91456, ContributionPoint = 10 };
        expedition.AddMember(member);
        var character = new Character(null) { Id = member.CharacterId, Expedition = expedition, HonorPoint = 40, VocationPoint = 55, LeadershipPoint = 30 };

        var payload = new SCCharacterGamePointsPacket(character).Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(payload)).IsEqualTo("28000000370000000A000000" + new string('0', 72) + "1E00000000000000");
    }

    [Test]
    public async Task ContributionAwardUsesTheCurrentGuildMember()
    {
        var expedition = new Expedition();
        var recipient = new ExpeditionMember { CharacterId = 91456 };
        var otherMember = new ExpeditionMember { CharacterId = 114289, ContributionPoint = 50 };
        expedition.AddMember(recipient);
        expedition.AddMember(otherMember);

        await Assert.That(expedition.AwardContributionPoint(recipient.CharacterId, 10)).IsEqualTo(recipient);
        await Assert.That(expedition.AwardContributionPoint(123, 10)).IsNull();
        await Assert.That(recipient.ContributionPoint).IsEqualTo(10);
        await Assert.That(otherMember.ContributionPoint).IsEqualTo(50);
    }

    [Test]
    public async Task SpentContribution_NeedsEnoughPointsAndIsSavedDownToZero()
    {
        var expedition = new Expedition();
        var member = new ExpeditionMember { CharacterId = 91456 };
        expedition.AddMember(member);
        var quests = new CharacterQuests(new Character(null) { Id = member.CharacterId, Expedition = expedition });

        await Assert.That(expedition.SpendContributionPoint(member.CharacterId, 30)).IsNull();
        await Assert.That(quests.CaptureCompletionSaveState().IsContributionChanged).IsFalse();

        expedition.AwardContributionPoint(member.CharacterId, 30);
        await Assert.That(expedition.SpendContributionPoint(member.CharacterId, 31)).IsNull();
        await Assert.That(expedition.SpendContributionPoint(member.CharacterId, -5)).IsNull();
        await Assert.That(expedition.SpendContributionPoint(123, 30)).IsNull();
        await Assert.That(expedition.SpendContributionPoint(member.CharacterId, 30)).IsEqualTo(member);
        await Assert.That(member.ContributionPoint).IsEqualTo(0);
        await Assert.That(quests.CaptureCompletionSaveState().IsContributionChanged).IsTrue();
    }

    [Test]
    public async Task QuestSaveStateKeepsCompletedFlagsAndContributionFromOneSnapshot()
    {
        var expedition = new Expedition();
        var member = new ExpeditionMember { CharacterId = 91456 };
        expedition.AddMember(member);
        var character = new Character(null) { Id = member.CharacterId, Expedition = expedition };
        var quests = new CharacterQuests(character);
        quests.SetCompletedQuestFlag(7662, false);

        var before = quests.CaptureCompletionSaveState();
        quests.SetCompletedQuestFlag(7662, true);
        expedition.AwardContributionPoint(member.CharacterId, 10);
        var after = quests.CaptureCompletionSaveState();

        await Assert.That(before.ContributionPoint).IsEqualTo(0);
        await Assert.That(before.Quests[0].Body[5]).IsEqualTo((byte)0);
        await Assert.That(after.ContributionPoint).IsEqualTo(10);
        await Assert.That(after.Quests[0].Body[5]).IsEqualTo((byte)0x40);
    }

    [Test]
    [Arguments(1, 1)]
    [Arguments(20, 1)]
    [Arguments(21, 2)]
    public async Task SendExpeditionInfo_ClosesTheMemberListWithItsTotal(int members, int lists)
    {
        var (character, received) = MakeMember(1, FactionsEnum.NuiaAlliance);
        character.Expedition = MakeExpedition(character, 255);
        for (var i = 1; i < members; i++)
            character.Expedition.AddMember(new ExpeditionMember { CharacterId = 100u + (uint)i, Name = "Member", Memo = "" });

        ExpeditionManager.SendExpeditionInfo(character);

        await Assert.That(received[0]).IsTypeOf<SCExpeditionRolePolicyListPacket>();
        await Assert.That(received.Count(packet => packet is SCExpeditionMemberListPacket)).IsEqualTo(lists);
        await Assert.That(received[^2]).IsTypeOf<SCExpeditionMemberListEndPacket>();
        await Assert.That(received[^2].TypeId).IsEqualTo((ushort)0x2BD);
        await Assert.That(Convert.ToHexString(received[^2].Write(new PacketStream()).GetBytes())).IsEqualTo($"{members:X2}000000D2040000");
        await Assert.That(received[^1]).IsTypeOf<SCExpeditionDescReceivedPacket>();
    }

    [Test]
    [Arguments((byte)255, FactionsEnum.NuiaAlliance, false, true, null)]
    [Arguments((byte)0, FactionsEnum.NuiaAlliance, false, false, null)]
    [Arguments((byte)255, FactionsEnum.HaranyaAlliance, false, false, ErrorMessageType.ExpeditionBadFaction)]
    [Arguments((byte)255, FactionsEnum.NuiaAlliance, true, false, ErrorMessageType.ExpeditionOtherExpedition)]
    public async Task Invite_SendsTheInvitationOrTellsWhyNot(byte role, FactionsEnum faction, bool hasGuild, bool arrives, ErrorMessageType? error)
    {
        var (inviter, answers) = MakeMember(1, FactionsEnum.NuiaAlliance);
        inviter.Expedition = MakeExpedition(inviter, role);
        var (invited, received) = MakeMember(2, faction);
        invited.Expedition = hasGuild ? new Expedition() : null;
        var world = Mock.Of<IWorldManager>();
        world.GetCharacter("Name2").Returns(invited);
        var manager = new ExpeditionManager(null, null, world.Object, null);

        manager.Invite(inviter.Connection, "Name2");

        await Assert.That(received.Count(packet => packet is SCExpeditionInvitationPacket)).IsEqualTo(arrives ? 1 : 0);
        await Assert.That(answers.Count(packet => packet is SCErrorMsgPacket)).IsEqualTo(error == null ? 0 : 1);
        if (error != null)
            await Assert.That(BitConverter.ToInt16(answers.Single().Write(new PacketStream()).GetBytes())).IsEqualTo((short)error);
    }

    [Test]
    public async Task ReplyInvite_WithoutAnInvitation_ChangesNothing()
    {
        var (character, received) = MakeMember(1, FactionsEnum.NuiaAlliance);
        var manager = new ExpeditionManager(null, null, null, null);

        manager.ReplyInvite(character.Connection, (FactionsEnum)1234, 2, true);

        await Assert.That(character.Expedition).IsNull();
        await Assert.That(received.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ChangeMemberRole_UnknownRole_ChangesNothing()
    {
        var (leader, _) = MakeMember(1, FactionsEnum.NuiaAlliance);
        leader.Expedition = MakeExpedition(leader, 255);
        leader.Expedition.Policies.Single(policy => policy.Role == 255).Promote = true;
        leader.Expedition.AddMember(new ExpeditionMember { CharacterId = 2, Name = "Member", Memo = "" });

        ExpeditionManager.ChangeMemberRole(leader.Connection, 77, 2);

        await Assert.That(leader.Expedition.GetMember(2).Role).IsEqualTo((byte)0);
    }

    private static (Character Character, List<GamePacket> Received) MakeMember(uint id, FactionsEnum alliance)
    {
        var received = new List<GamePacket>();
        var character = new Character(null) { Id = id, Name = $"Name{id}", Faction = new SystemFaction { MotherId = alliance } };
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = received.Add }) { ActiveChar = character };
        return (character, received);
    }

    private static Expedition MakeExpedition(Character character, byte role)
    {
        var expedition = new Expedition { Id = (FactionsEnum)1234, Name = "Guild" };
        expedition.AddMember(new ExpeditionMember { CharacterId = character.Id, Name = character.Name, Memo = "", Role = role });
        expedition.Policies.Add(new ExpeditionRolePolicy { Role = 0, Name = "Apprentice" });
        expedition.Policies.Add(new ExpeditionRolePolicy { Role = 255, Name = "General", Invite = true });
        return expedition;
    }

    [Test]
    public async Task Constructor_DoesNotCallDeps()
    {
        var mockExpId = Mock.Of<IExpeditionIdManager>();
        var mockTeam = Mock.Of<ITeamManager>();
        var mockWorld = Mock.Of<IWorldManager>();
        var mockChat = Mock.Of<IChatManager>();
        var manager = new ExpeditionManager(mockExpId.Object, mockTeam.Object, mockWorld.Object, mockChat.Object);

        await Assert.That(manager).IsNotNull();
        Mock.VerifyNoOtherCalls(mockExpId);
        Mock.VerifyNoOtherCalls(mockTeam);
        Mock.VerifyNoOtherCalls(mockWorld);
        Mock.VerifyNoOtherCalls(mockChat);
    }

    [Test]
    public async Task Expedition_MapsExpeditionsColumns()
    {
        var type = typeof(Expedition);
        await Assert.That(type.GetProperty("Id")).IsNotNull();
        await Assert.That(type.GetProperty("MotherId")).IsNotNull();
        await Assert.That(type.GetProperty("Name")).IsNotNull();
        await Assert.That(type.GetProperty("OwnerId")).IsNotNull();
        await Assert.That(type.GetProperty("OwnerName")).IsNotNull();
        await Assert.That(type.GetProperty("Created")).IsNotNull();
        await Assert.That(type.GetProperty("Members")).IsNotNull();
        await Assert.That(type.GetProperty("Policies")).IsNotNull();
    }

    [Test]
    public async Task ExpeditionMember_MapsExpeditionMembersColumns()
    {
        var type = typeof(ExpeditionMember);
        await Assert.That(type.GetProperty("CharacterId")).IsNotNull();
        await Assert.That(type.GetProperty("ExpeditionId")).IsNotNull();
        await Assert.That(type.GetProperty("Name")).IsNotNull();
        await Assert.That(type.GetProperty("Level")).IsNotNull();
        await Assert.That(type.GetProperty("Role")).IsNotNull();
        await Assert.That(type.GetProperty("LastWorldLeaveTime")).IsNotNull();
        await Assert.That(type.GetProperty("Abilities")).IsNotNull();
        await Assert.That(type.GetProperty("Memo")).IsNotNull();
    }

    [Test]
    public async Task ExpeditionRolePolicy_MapsExpeditionRolePoliciesColumns()
    {
        var type = typeof(ExpeditionRolePolicy);
        await Assert.That(type.GetProperty("ExpeditionId")).IsNotNull();
        await Assert.That(type.GetProperty("Role")).IsNotNull();
        await Assert.That(type.GetProperty("Name")).IsNotNull();
        await Assert.That(type.GetProperty("DominionDeclare")).IsNotNull();
        await Assert.That(type.GetProperty("Invite")).IsNotNull();
        await Assert.That(type.GetProperty("Expel")).IsNotNull();
        await Assert.That(type.GetProperty("Promote")).IsNotNull();
        await Assert.That(type.GetProperty("Dismiss")).IsNotNull();
        await Assert.That(type.GetProperty("Chat")).IsNotNull();
        await Assert.That(type.GetProperty("ManagerChat")).IsNotNull();
        await Assert.That(type.GetProperty("SiegeMaster")).IsNotNull();
        await Assert.That(type.GetProperty("JoinSiege")).IsNotNull();
    }
}
