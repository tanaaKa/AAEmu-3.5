using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;

using AAEmu.Game.Core.Managers.Bots.Navigation;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Xml;
using AAEmu.Game.Physics.Static;
using AAEmu.Geometry.Abstractions;
using AAEmu.UnitTests.Game.Core.Managers.Bots.Navigation;
using AAEmu.UnitTests.Geometry;

namespace AAEmu.UnitTests.Game.Models.Game.World;

public class FloorQueryTests
{
    [Test]
    public async Task Nearest_SeveralFloors_TakesTheClosestOfTheSameStorey()
    {
        await Assert.That(FloorQuery.Nearest(100f, 104f, 99f, 111f)).IsEqualTo(99f);
        await Assert.That(FloorQuery.Nearest(100f, null, 111f, null)).IsEqualTo(111f);
        await Assert.That(FloorQuery.Nearest(100f, 120f, null, 80f)).IsNull();
    }

    [Test]
    public async Task GetFloor_OnlyTheTerrainIsKnown_IsTheTerrain()
    {
        var floor = new FloorQuery(FlatWorld(50f));

        await Assert.That(floor.GetFloor(100f, 100f, 51f)).IsEqualTo(50f).Within(0.01f);
        await Assert.That(floor.GetFloor(100f, 100f, 58f)).IsEqualTo(50f).Within(0.01f);
        await Assert.That(floor.GetFloor(100f, 100f, 300f)).IsEqualTo(50f).Within(0.01f);
    }

    [Test]
    public async Task GetFloor_FarAboveTheTerrainOfADungeon_KeepsTheHeight()
    {
        var template = FlatWorld(50f);
        template.Name = "instance_howling_abyss";
        var floor = new FloorQuery(template);

        await Assert.That(floor.GetFloor(100f, 100f, 127f)).IsEqualTo(127f);
        await Assert.That(floor.GetFloor(100f, 100f, 65f)).IsEqualTo(50f).Within(0.01f);
    }

    [Test]
    public async Task GetFloor_OutsideTheMap_KeepsTheHeight()
    {
        var floor = new FloorQuery(FlatWorld(50f));

        await Assert.That(floor.GetFloor(-100f, 100f, 33f)).IsEqualTo(33f);
        await Assert.That(floor.GetFloor(5000f, 100f, 33f)).IsEqualTo(33f);
    }

    [Test]
    public async Task GetFloor_BuildingOnTheTerrain_CountsForWhoeverIsOnTopOfIt()
    {
        // The top of the box is at 11 meters
        var template = FlatWorld(9f);
        var geometry = new StaticGeometryManager(new MemoryFiles(new Dictionary<string, byte[]>
        {
            ["game/worlds/main_world/cells/000_000/client/object.dat"] = ObjectDat.WithBoxBrushes("game/objects/test_box.cgf", [new Vector3(100f, 100f, 10f)]),
            ["game/objects/test_box.cgf"] = CgfFixture.WithBoxProxy()
        }));
        await geometry.EnsureZoneAsync(template, 137);
        var floor = new FloorQuery(template, geometry);

        await Assert.That(floor.GetFloor(100f, 100f, 11f)).IsEqualTo(11f).Within(0.01f);
        await Assert.That(floor.GetFloor(100f, 100f, 9f)).IsEqualTo(9f).Within(0.01f);
        await Assert.That(floor.GetFloor(120f, 100f, 11f)).IsEqualTo(9f).Within(0.01f);
    }

    [Test]
    public async Task GetLanding_FarAboveTheGround_IsTheFirstThingBelow()
    {
        // The top of the box is at 11 meters
        var template = FlatWorld(9f);
        var geometry = new StaticGeometryManager(new MemoryFiles(new Dictionary<string, byte[]>
        {
            ["game/worlds/main_world/cells/000_000/client/object.dat"] = ObjectDat.WithBoxBrushes("game/objects/test_box.cgf", [new Vector3(100f, 100f, 10f)]),
            ["game/objects/test_box.cgf"] = CgfFixture.WithBoxProxy()
        }));
        await geometry.EnsureZoneAsync(template, 137);
        var floor = new FloorQuery(template, geometry);

        await Assert.That(floor.GetLanding(100f, 100f, 56f)!.Value).IsEqualTo(11f).Within(0.01f);
        await Assert.That(floor.GetLanding(100f, 100f, 11f)!.Value).IsEqualTo(11f).Within(0.01f);
        await Assert.That(floor.GetLanding(120f, 100f, 56f)!.Value).IsEqualTo(9f).Within(0.01f);
        await Assert.That(floor.GetLanding(-100f, 100f, 56f)).IsNull();
        await Assert.That(new FloorQuery(FlatWorld(9f)).GetLanding(100f, 100f, 56f)!.Value).IsEqualTo(9f).Within(0.01f);
    }

    [Test]
    public async Task PutOnFloor_PointsAboveTheTerrain_ComeDown()
    {
        var route = new FloorQuery(FlatWorld(50f)).PutOnFloor([new Vector3(10f, 20f, 52f), new Vector3(30f, 40f, 47f)]);

        await Assert.That(route.Select(point => (point.X, point.Y))).IsEquivalentTo([(10f, 20f), (30f, 40f)]);
        await Assert.That(route.All(point => MathF.Abs(point.Z - 50f) < 0.01f)).IsTrue();
        await Assert.That(new FloorQuery(FlatWorld(50f)).PutOnFloor(null).Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(4.6f, 9f)]
    [Arguments(0.5f, 9.5f)]
    [Arguments(14f, 23f)]
    public async Task HeightForWanderer_AboveOpenGround_ComesDownFromAFewMetres(float above, float expected)
    {
        var template = FlatWorld(9f);
        template.Floor = new FloorQuery(template);

        await Assert.That(NpcSpawnArea.HeightForWanderer(template, new Vector3(50f, 100f, 9f + above))).IsEqualTo(expected).Within(0.01f);
    }

    [Test]
    public async Task HeightForWanderer_AboveABuilding_IsItsFloorOnceItIsRead()
    {
        // The top of the box is at 11 meters
        var template = FlatWorld(9f);
        var geometry = new StaticGeometryManager(new MemoryFiles(new Dictionary<string, byte[]>
        {
            ["game/worlds/main_world/cells/000_000/client/object.dat"] = ObjectDat.WithBoxBrushes("game/objects/test_box.cgf", [new Vector3(100f, 100f, 10f)]),
            ["game/objects/test_box.cgf"] = CgfFixture.WithBoxProxy()
        }));
        template.Floor = new FloorQuery(template, geometry);

        // Asking for it starts the reading in the background, so the first answer comes from a zone that is not there
        await Assert.That(template.Floor.IsLoaded(100f, 100f)).IsFalse();

        await geometry.EnsureZoneAsync(template, 137);
        await Assert.That(template.Floor.IsLoaded(100f, 100f)).IsTrue();
        await Assert.That(NpcSpawnArea.HeightForWanderer(template, new Vector3(100f, 100f, 12.5f))).IsEqualTo(11f).Within(0.01f);
        await Assert.That(NpcSpawnArea.HeightForWanderer(template, new Vector3(100f, 100f, 11.1f))).IsEqualTo(11.1f).Within(0.01f);
    }

    [Test]
    public async Task TryGroundNear_WideTriangleOverAHollow_IsTheTerrain()
    {
        // The corners of the triangles are far away on higher ground
        var cache = new NavCache(new OneBlock(new GridMesh(0, 0, 1) { Height = 17f }.Data()), 1 << 20, 0.1f);

        await Assert.That(new NavMeshGround(FlatWorld(9f), cache).TryGroundNear(60f, 90f, 15f, out var height)).IsTrue();
        await Assert.That(height).IsEqualTo(9f).Within(0.01f);
    }

    private static WorldTemplate FlatWorld(float height)
    {
        var template = new WorldTemplate { Id = 1, Name = "main_world", CellX = 1, CellY = 1, HeightMaxCoefficient = ushort.MaxValue / 1024d };
        template.XmlWorldZones = new ConcurrentDictionary<uint, XmlWorldZone>
        {
            [137] = new XmlWorldZone
            {
                Id = 137,
                Name = "test_zone",
                Cells = new ConcurrentDictionary<(int, int), XmlWorldCell> { [(0, 0)] = new XmlWorldCell { X = 0, Y = 0 } }
            }
        };
        template.ZoneKeyByRegions = new uint[WorldManager.SECTORS_PER_CELL, WorldManager.SECTORS_PER_CELL];
        for (var x = 0; x < WorldManager.SECTORS_PER_CELL; x++)
            for (var y = 0; y < WorldManager.SECTORS_PER_CELL; y++)
                template.ZoneKeyByRegions[x, y] = 137;

        var samples = new ushort[WorldManager.CELL_HMAP_RESOLUTION, WorldManager.CELL_HMAP_RESOLUTION];
        for (var x = 0; x < WorldManager.CELL_HMAP_RESOLUTION; x++)
            for (var y = 0; y < WorldManager.CELL_HMAP_RESOLUTION; y++)
                samples[x, y] = 1000;

        var cell = new WorldCell(0, 0, template);
        typeof(WorldCell).GetProperty(nameof(WorldCell.HeightMap), BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(cell, samples);
        typeof(WorldCell).GetProperty(nameof(WorldCell.HeightCoefficient))!.SetValue(cell, 1000d / height);
        typeof(WorldCell).GetProperty(nameof(WorldCell.HasHeightMap))!.SetValue(cell, true);
        typeof(WorldCell).GetProperty(nameof(WorldCell.Loaded))!.SetValue(cell, true);
        template.Cells[0, 0] = cell;
        return template;
    }

    private sealed class OneBlock(NavBlockData data) : INavBlockSource
    {
        public NavBlockData Load(string worldName, int blockX, int blockY) => data;
    }

    private sealed class MemoryFiles(Dictionary<string, byte[]> files) : IGeometryFileSource
    {
        public byte[] TryReadBytes(string path) => files.GetValueOrDefault(path);
    }
}
