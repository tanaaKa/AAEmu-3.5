using AAEmu.Game.Models.Game.Transfers;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Models.Game.Transfers;

public class TransferRoadsTests
{
    private static TransferRoads Road(params float[] places)
    {
        return new TransferRoads { Name = "ferry", Pos = places.Select(x => new WorldSpawnPosition { X = x, Y = 50f, Z = 155f }).ToList() };
    }

    private static string Places(TransferRoads road) => string.Join(" ", road.Pos.Select(position => position.X));

    [Test]
    public async Task Join_HalvesOfTwoZones_MakesOneRoadInEitherOrder()
    {
        var west = Road(0f, 100f, 200f);
        var east = Road(218f, 300f, 400f);

        await Assert.That(Places(TransferRoads.Join([west, east]))).IsEqualTo("0 100 200 218 300 400");
        await Assert.That(Places(TransferRoads.Join([east, west]))).IsEqualTo("0 100 200 218 300 400");
        await Assert.That(west.Pos.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Join_CopyOrVariantOfTheSameRoad_KeepsTheFirst()
    {
        var road = TransferRoads.Join([Road(0f, 100f, 200f), Road(0f, 100f, 200f), Road(8f, 120f, 190f)]);

        await Assert.That(Places(road)).IsEqualTo("0 100 200");
    }

    [Test]
    public async Task Join_ShortCopy_IsNotAppended()
    {
        await Assert.That(Places(TransferRoads.Join([Road(0f, 3f, 6f), Road(0f, 3f, 6f)]))).IsEqualTo("0 3 6");
    }

    [Test]
    public async Task Join_PieceFarAway_IsLeftOut()
    {
        await Assert.That(Places(TransferRoads.Join([Road(0f, 100f), Road(500f, 600f)]))).IsEqualTo("0 100");
    }

    [Test]
    public async Task Join_NothingFound_ReturnsNull()
    {
        await Assert.That(TransferRoads.Join([])).IsNull();
    }
}
