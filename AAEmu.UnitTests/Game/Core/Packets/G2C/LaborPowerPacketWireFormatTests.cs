using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

public class LaborPowerPacketWireFormatTests
{
    // Fields are the amount, the server labor, the packed proficiency with its points, and the rank
    [Test]
    [Arguments(10, 0, 0, (byte)0, "0A000000" + "00000000" + "000000" + "00")]
    [Arguments(-5, 6, 5, (byte)2, "FBFFFFFF" + "00000000" + "000605" + "02")]
    [Arguments(-125, 31, 300, (byte)5, "83FFFFFF" + "00000000" + "041F2C01" + "05")]
    [Arguments(-5, 6, -3, (byte)2, "FBFFFFFF" + "00000000" + "000600" + "02")]
    public async Task Write_KeepsTheProficiencyApartFromTheLabor(int amount, int proficiency, int points, byte rank, string expected)
    {
        var payload = new SCCharacterLaborPowerChangedPacket(amount, proficiency, points, rank).Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(payload)).IsEqualTo(expected);
    }
}
