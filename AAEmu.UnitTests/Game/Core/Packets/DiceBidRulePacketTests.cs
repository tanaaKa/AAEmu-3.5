using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Team;

namespace AAEmu.UnitTests.Game.Core.Packets;

public class DiceBidRulePacketTests
{
    [Test]
    public async Task Write_AutoBid_MatchesTheFieldsOfTheRequest()
    {
        var bytes = new SCDiceBidRuleChangePacket(150, 1006, DiceBidRuleKind.AutoAccept).Write(new PacketStream()).GetBytes();

        // The first nine bytes a 3.5 client sent for this choice
        await Assert.That(Convert.ToHexString(bytes)).IsEqualTo("96000000EE03000002");
    }
}
