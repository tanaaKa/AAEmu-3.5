using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;

namespace AAEmu.UnitTests.Game.Core.Packets;

public class AskToJoinTeamPacketTests
{
    [Test]
    public async Task Write_Invite_EndsWithTheLogEventId()
    {
        var stream = new PacketStream(new SCAskToJoinTeamPacket(7, 42, "Inviter", true).Write(new PacketStream()).GetBytes());

        await Assert.That(stream.ReadUInt32()).IsEqualTo(7u);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(42u);
        await Assert.That(stream.ReadString()).IsEqualTo("Inviter");
        await Assert.That(stream.ReadBoolean()).IsTrue();
        await Assert.That(stream.LeftBytes).IsEqualTo(sizeof(ulong));
        await Assert.That(stream.ReadUInt64()).IsEqualTo(0ul);
    }
}
