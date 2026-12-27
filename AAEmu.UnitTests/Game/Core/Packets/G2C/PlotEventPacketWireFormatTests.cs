using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Skills.Plots;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

public class PlotEventPacketWireFormatTests
{
    private const uint CasterId = 93613;

    [Test]
    public async Task PlotEvent_PositionTarget_WritesFullPositionBeforeTheOtherFields()
    {
        using var place = new Transform(null, null, 13500.5f, 15200.25f, 101.5f);
        var stream = Write(new PlotObject(place), 1);

        await AssertHeader(stream);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)PlotObjectType.POSITION);
        await Assert.That(Helpers.ConvertLongX(stream.ReadInt64())).IsEqualTo(13500.5f);
        await Assert.That(Helpers.ConvertLongY(stream.ReadInt64())).IsEqualTo(15200.25f);
        await Assert.That(stream.ReadSingle()).IsEqualTo(101.5f);
        stream.ReadBytes(3); // Rotation
        await AssertTail(stream, 1, 0);
    }

    [Test]
    public async Task PlotEvent_PositionTargetWithoutUnits_EndsAfterTheFlag()
    {
        using var place = new Transform(null, null, 1f, 2f, 3f);
        var stream = Write(new PlotObject(place), 0);

        await AssertHeader(stream);
        stream.ReadBytes(1 + 8 + 8 + 4 + 3);
        await AssertTail(stream, 0, 0);
    }

    [Test]
    public async Task PlotEvent_UnitTarget_WritesOnlyTheObjectId()
    {
        var stream = Write(new PlotObject(74387u), 1);

        await AssertHeader(stream);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)PlotObjectType.UNIT);
        await Assert.That(stream.ReadBc()).IsEqualTo(74387u);
        await AssertTail(stream, 1, 74387);
    }

    private static PacketStream Write(PlotObject target, byte unitCount)
    {
        var packet = new SCPlotEventPacket(2064, 6755, 21571, new PlotObject(CasterId), target, 0, 139, 2, 0, unitCount);
        var stream = packet.Write(new PacketStream());
        stream.Rollback();
        return stream;
    }

    private static async Task AssertHeader(PacketStream stream)
    {
        await Assert.That(stream.ReadUInt16()).IsEqualTo((ushort)2064);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(6755u);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(21571u);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)PlotObjectType.UNIT);
        await Assert.That(stream.ReadBc()).IsEqualTo(CasterId);
    }

    private static async Task AssertTail(PacketStream stream, byte unitCount, uint unitId)
    {
        await Assert.That(stream.ReadUInt64()).IsEqualTo(0ul);
        await Assert.That(stream.ReadBc()).IsEqualTo(0u);
        await Assert.That(stream.ReadUInt16()).IsEqualTo((ushort)139);
        await Assert.That(stream.ReadBc()).IsEqualTo(0u);
        await Assert.That(stream.ReadInt16()).IsEqualTo((short)0);
        await Assert.That(stream.ReadByte()).IsEqualTo(unitCount);
        for (var i = 0; i < unitCount; i++)
            await Assert.That(stream.ReadBc()).IsEqualTo(unitId);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)2);
        await Assert.That(stream.Pos).IsEqualTo(stream.Count);
    }
}
