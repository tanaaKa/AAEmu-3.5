using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

/// <summary>
/// The client logged "sc error; cur=64026 prev=222" at the start of every arena round. It reads both ids as 4 bytes.
/// With 2 bytes each it took the header of the second packet for the rest of the first one, and 0xFA of skill 12026
/// became a part of the packet number 64026.
/// </summary>
public class SCSkillCooldownResetPacketTests
{
    [Test]
    public async Task Write_SkillAndTag_AreFourBytesEach()
    {
        var character = new Character(null) { ObjId = 0x1A2B3C };
        var body = new SCSkillCooldownResetPacket(character, 12026, 3291, gcd: true, resetSkillTags: true)
            .Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(body)).IsEqualTo("3C2B1A" + "FA2E0000" + "DB0C0000" + "01010000");
    }
}
