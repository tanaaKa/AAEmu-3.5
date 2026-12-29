using AAEmu.Commons.Network;
using AAEmu.Game.Models.Game.Skills;

namespace AAEmu.UnitTests.Game.Models.Game.Skills;

public class PortalSkillObjectTests
{
    private const int PlaceSize = 1 + 4 + 8 + 8 + 4;

    [Test]
    public async Task APortalCastEndsWithTheZoneNumberTheClientReads()
    {
        var stream = Cast(7).Write(new PacketStream());
        stream.Rollback();

        await Assert.That(stream.ReadByte()).IsEqualTo((byte)SkillObjectType.Unk1);
        stream.ReadBytes(PlaceSize);
        await Assert.That(stream.ReadInt32()).IsEqualTo(7);
        await Assert.That(stream.LeftBytes).IsEqualTo(0);
    }

    [Test]
    public async Task APortalCastComesBackAsItWasSent()
    {
        var stream = Cast(7).Write(new PacketStream());
        stream.Rollback();
        var read = (SkillObjectUnk1)SkillObject.ReadFrom(stream, stream.ReadByte());

        await Assert.That(read.Id).IsEqualTo(6);
        await Assert.That(read.IndunZoneKey).IsEqualTo(7);
        await Assert.That(stream.LeftBytes).IsEqualTo(0);
    }

    [Test]
    public async Task APortalCastWithoutTheZoneNumberIsStillRead()
    {
        var stream = new PacketStream().Write(Cast(0).Write(new PacketStream()).GetBytes()[..(1 + PlaceSize)]);
        stream.Rollback();
        var read = (SkillObjectUnk1)SkillObject.ReadFrom(stream, stream.ReadByte());

        await Assert.That(read.Id).IsEqualTo(6);
        await Assert.That(read.IndunZoneKey).IsEqualTo(0);
    }

    private static SkillObjectUnk1 Cast(int zone) =>
        new() { Flag = SkillObjectType.Unk1, Type = 1, Id = 6, X = 11140f, Y = 12080f, Z = 150f, IndunZoneKey = zone };
}
