using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

/// <summary>
/// The layout is the one x2game.dll of the 3.5 client reads
/// </summary>
public class TeamMemberPacketWireFormatTests
{
    [Test]
    public async Task RemoteMembers_TwoMembers_AreBothReadWholeByTheClient()
    {
        var stream = new SCTeamRemoteMembersExPacket(
        [
            Member(7, 28, 7002, 7002, 4460, 4460),
            Member(8, 55, 0, 70000, 200, 20000000)
        ]).Write(new PacketStream());
        stream.Pos = 0;

        await Assert.That(stream.ReadUInt32()).IsEqualTo(2u);
        await AssertMember(stream, 7, 28, [7002, 7002, 4460, 4460]);
        await AssertMember(stream, 8, 55, [0, 70000, 200, 20000000]);
        await Assert.That(stream.LeftBytes).IsEqualTo(0);
    }

    [Test]
    public async Task Disconnected_TeamAndMemberComeBeforeTheRecord()
    {
        var stream = new SCTeamMemberDisconnectedPacket(99, 7, Member(7, 28, 7002, 7002, 4460, 4460)).Write(new PacketStream());
        stream.Pos = 0;

        await Assert.That(stream.ReadUInt32()).IsEqualTo(99u);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(7u);
        await AssertMember(stream, 7, 28, [7002, 7002, 4460, 4460]);
        await Assert.That(stream.LeftBytes).IsEqualTo(0);
    }

    private static async Task AssertMember(PacketStream stream, uint id, byte level, long[] points)
    {
        await Assert.That(stream.ReadUInt32()).IsEqualTo(id);
        stream.ReadUInt64(); // zi
        await Assert.That(stream.ReadByte()).IsEqualTo(level);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)3); // heirLevel
        await Assert.That(string.Join(" ", stream.ReadPisc(4))).IsEqualTo(string.Join(" ", points));
        stream.ReadBytes(9); // position
        await Assert.That(string.Join(" ", stream.ReadBytes(3))).IsEqualTo($"{(byte)AbilityType.Will} {(byte)AbilityType.Fight} {(byte)AbilityType.Magic}");
        await Assert.That(string.Join(" ", stream.ReadBytes(3))).IsEqualTo(string.Join(" ", Enumerable.Repeat((byte)AbilityType.None, 3)));
        await Assert.That(stream.ReadBoolean()).IsTrue(); // isOffline
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)DiceBidRuleKind.AutoGiveUp);
    }

    private static TeamMember Member(uint id, byte level, int hp, int maxHp, int mp, int maxMp)
    {
        return new TeamMember(new FixedCharacter(maxHp, maxMp)
        {
            Id = id, Level = level, HeirLevel = 3, Hp = hp, Mp = mp,
            Ability1 = AbilityType.Will, Ability2 = AbilityType.Fight, Ability3 = AbilityType.Magic
        }) { DiceBidRule = DiceBidRuleKind.AutoGiveUp };
    }

    /// <summary>The real maximum values need formulas from the game data</summary>
    private class FixedCharacter(int maxHp, int maxMp) : Character(new UnitCustomModelParams())
    {
        public override int MaxHp => maxHp;
        public override int MaxMp => maxMp;
    }
}
