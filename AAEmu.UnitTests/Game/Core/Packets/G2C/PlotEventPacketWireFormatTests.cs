using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Skills.Plots;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

public class PlotEventPacketWireFormatTests
{
    private const uint CasterId = 93613;
    private const int PositionSize = 8 + 8 + 4 + 4;

    [Test]
    public async Task PlotEvent_PositionTarget_WritesFullPositionBeforeTheOtherFields()
    {
        using var place = new Transform(null, null, 13500.5f, 15200.25f, 101.5f);
        place.Local.SetZRotation(1.25f);
        var stream = Write(new PlotObject(place), 0u);

        await AssertHeader(stream);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)PlotObjectType.POSITION);
        await Assert.That(Helpers.ConvertLongX(stream.ReadInt64())).IsEqualTo(13500.5f);
        await Assert.That(Helpers.ConvertLongY(stream.ReadInt64())).IsEqualTo(15200.25f);
        await Assert.That(stream.ReadSingle()).IsEqualTo(101.5f);
        await Assert.That(stream.ReadSingle()).IsEqualTo(1.25f);
        await AssertTail(stream, 0u);
    }

    [Test]
    public async Task PlotEvent_AreaThatHitsNobody_NamesNoUnit()
    {
        using var place = new Transform(null, null, 1f, 2f, 3f);
        var stream = Write(new PlotObject(place));

        await AssertHeader(stream);
        stream.ReadBytes(1 + PositionSize);
        await AssertTail(stream);
    }

    [Test]
    public async Task PlotEvent_AreaThatHitsSeveral_NamesEachOfThem()
    {
        using var place = new Transform(null, null, 1f, 2f, 3f);
        var stream = Write(new PlotObject(place), 74387u, 74388u, 74389u);

        await AssertHeader(stream);
        stream.ReadBytes(1 + PositionSize);
        await AssertTail(stream, 74387u, 74388u, 74389u);
    }

    [Test]
    public async Task PlotEvent_MoreUnitsThanTheCountHolds_WritesAsManyAsItSays()
    {
        var stream = Write(new PlotObject(74387u), [.. Enumerable.Repeat(74387u, 300)]);

        await AssertHeader(stream);
        stream.ReadBytes(1 + 3);
        await AssertTail(stream, [.. Enumerable.Repeat(74387u, 255)]);
    }

    [Test]
    public async Task PlotEvent_UnitTarget_WritesOnlyTheObjectId()
    {
        var stream = Write(new PlotObject(74387u), 74387u);

        await AssertHeader(stream);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)PlotObjectType.UNIT);
        await Assert.That(stream.ReadBc()).IsEqualTo(74387u);
        await AssertTail(stream, 74387u);
    }

    private static PacketStream Write(PlotObject target, params uint[] units)
    {
        var packet = new SCPlotEventPacket(2064, 6755, 21571, new PlotObject(CasterId), target, 0, 139, 2, 0, units);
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

    private static async Task AssertTail(PacketStream stream, params uint[] units)
    {
        await Assert.That(stream.ReadUInt64()).IsEqualTo(0ul);
        await Assert.That(stream.ReadBc()).IsEqualTo(0u);
        await Assert.That(stream.ReadUInt16()).IsEqualTo((ushort)139);
        await Assert.That(stream.ReadBc()).IsEqualTo(0u);
        await Assert.That(stream.ReadInt16()).IsEqualTo((short)0);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)units.Length);
        foreach (var unit in units)
            await Assert.That(stream.ReadBc()).IsEqualTo(unit);
        await Assert.That(stream.ReadByte()).IsEqualTo((byte)2);
        await Assert.That(stream.Pos).IsEqualTo(stream.Count);
    }
}
