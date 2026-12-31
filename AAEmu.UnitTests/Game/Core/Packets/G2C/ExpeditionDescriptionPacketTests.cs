using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

public class ExpeditionDescriptionPacketTests
{
    [Test]
    [Arguments(0, 700u, false)]
    [Arguments(-1, 0u, true)]
    public async Task Write_CarriesLevelAndExperienceAfterTheGuildItself(int daysAgo, uint dailyExp, bool isLevelUp)
    {
        var updatedAt = DateTime.UtcNow.AddDays(daysAgo);
        var expedition = new Expedition { Id = (FactionsEnum)500, Name = "Coalition", OwnerId = 7, OwnerName = "Leader" };
        expedition.Progress.Restore(3, 45000, 700, updatedAt);

        var stream = new SCExpeditionDescReceivedPacket(expedition, isLevelUp).Write(new PacketStream());
        stream.Pos = expedition.Write(new PacketStream()).Count;

        await Assert.That(stream.ReadUInt32()).IsEqualTo(3u);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(45000u);
        await Assert.That(stream.ReadInt64()).IsEqualTo(0L); // protectDate
        await Assert.That(stream.ReadUInt32()).IsEqualTo(0u); // warDeposit
        await Assert.That(stream.ReadUInt32()).IsEqualTo(dailyExp);
        await Assert.That(stream.ReadInt64()).IsEqualTo(((DateTimeOffset)updatedAt).ToUnixTimeSeconds());
        await Assert.That(stream.ReadBoolean()).IsEqualTo(isLevelUp);
        await Assert.That(stream.ReadInt16()).IsEqualTo((short)0);
        await Assert.That(stream.ReadString()).IsEqualTo("");
        await Assert.That(stream.ReadString()).IsEqualTo("");
        await Assert.That(stream.LeftBytes).IsEqualTo(20);
    }
}
