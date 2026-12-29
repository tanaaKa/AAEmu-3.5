using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Items;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

public class CSBagHandleSelectiveItemsPacketTests
{
    // Recorded from a 3.5 client
    [Test]
    [Arguments("0213090009000500000001010000000000000000000000000000000000", 19, 1u)]
    [Arguments("02190900090005000000010B0000000000000000000000000000000000", 25, 11u)]
    [Arguments("02040900090005000000010B0000000000000000000000000000000000", 4, 11u)]
    public async Task ReadFields_RecordedPacket_GivesSlotAndPick(string bytes, int slot, uint pick)
    {
        var packet = new CSBagHandleSelectiveItemsPacket();

        packet.ReadFields(new PacketStream(Convert.FromHexString(bytes)));

        await Assert.That(packet.BoxSlotType).IsEqualTo(SlotType.Inventory);
        await Assert.That((int)packet.BoxSlot).IsEqualTo(slot);
        await Assert.That(packet.Picks).IsEquivalentTo(new[] { pick });
    }

    [Test]
    public async Task ReadFields_CountBeyondThePacket_StopsAtItsEnd()
    {
        var packet = new CSBagHandleSelectiveItemsPacket();

        packet.ReadFields(new PacketStream(Convert.FromHexString("02130900090005000000FF01000000")));

        await Assert.That(packet.Picks).IsEquivalentTo(new[] { 1u });
    }
}
