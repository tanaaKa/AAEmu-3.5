#nullable enable

using AAEmu.Commons.Network;
using AAEmu.Login.Core.Network.Connections;
using AAEmu.Login.Core.Network.Login;
using AAEmu.Login.Core.Packets.L2C;
using AAEmu.Login.Models;

namespace AAEmu.UnitTests.Login.Core.Network.Connections;

public class LoginClientTests
{
    [Test]
    public async Task SendAuthSuccessAsync_AnyAccount_OpensAllExtraCharacterSlots()
    {
        var sent = new List<LoginPacket>();
        var connection = Mock.Of<ILoginConnection>();
        connection.SendPacketAsync(Any<LoginPacket>(), Any<CancellationToken>())
            .Callback((p, _) => sent.Add(p));

        await new LoginClient(connection.Object).SendAuthSuccessAsync(new AccountId(100), CancellationToken.None);

        var limits = sent.OfType<ACJoinResponsePacket>().Single().Write(new PacketStream()).GetBytes();
        var opened = sent.OfType<ACAuthResponsePacket>().Single().Write(new PacketStream()).GetBytes();

        // One byte and one short come before the limits
        await Assert.That(limits[3]).IsEqualTo((byte)2);
        await Assert.That(limits[4]).IsEqualTo((byte)2);
        await Assert.That(opened[^1]).IsEqualTo(limits[4]);
    }
}
