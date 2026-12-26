using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Zones;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class SubZoneManagerTests
{
    private const uint ZoneKey = 133;

    [Test]
    public void Load_GoesOverTheTemplatesBecauseNoWorldExistsYet()
    {
        var mockWorld = Mock.Of<IWorldManager>();
        mockWorld.GetAllWorldTemplates().Returns([]);
        var manager = new SubZoneManager(mockWorld.Object, Mock.Of<IZoneManager>().Object);
        manager.Load();

        mockWorld.GetAllWorldTemplates().WasCalled(Times.Once);
        mockWorld.GetWorlds().WasCalled(Times.Never);
    }

    [Test]
    public async Task Load_SkipsZonesThatAreNotInTheDatabase()
    {
        var template = new WorldTemplate { Id = 1, Name = "test_world" };
        var mockWorld = Mock.Of<IWorldManager>();
        mockWorld.GetAllWorldTemplates().Returns([template]);
        mockWorld.GetZoneKeysByWorldId(1).Returns([ZoneKey]);

        new SubZoneManager(mockWorld.Object, Mock.Of<IZoneManager>().Object).Load();

        await Assert.That(template.SubZones.Count).IsEqualTo(0);
        await Assert.That(template.HousingZones.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(5f, true)]
    [Arguments(15f, false)]
    public async Task GetHousingZoneByPosition_FindsTheAreaOfTheZoneAtThatPlace(float position, bool inside)
    {
        var template = new WorldTemplate();
        template.HousingZones[ZoneKey] = [Square(7)];
        template.HousingZones[2] = [Square(99)];

        var result = Manager(template, position).GetHousingZoneByPosition(World(template), position, position);

        await Assert.That(result).IsEquivalentTo(inside ? new uint[] { 7 } : []);
    }

    [Test]
    public async Task GetHousingZoneByPosition_ZoneWithoutAreas_ReturnsEmpty()
    {
        var template = new WorldTemplate();

        var result = Manager(template, 5).GetHousingZoneByPosition(World(template), 5, 5);

        await Assert.That(result.Count).IsEqualTo(0);
    }

    [Test]
    public async Task GetSubZoneByPosition_FindsTheAreaOfTheZoneAtThatPlace()
    {
        var template = new WorldTemplate();
        template.SubZones[ZoneKey] = [Square(998)];

        var result = Manager(template, 5).GetSubZoneByPosition(template, 5, 5);

        await Assert.That(result).IsEquivalentTo(new uint[] { 998 });
    }

    private static Area Square(uint id)
    {
        return new Area { Id = id, _points = [new Point(0, 0, 0), new Point(10, 0, 0), new Point(10, 10, 0), new Point(0, 10, 0)] };
    }

    private static SubZoneManager Manager(WorldTemplate template, float position)
    {
        var mockWorld = Mock.Of<IWorldManager>();
        mockWorld.GetZoneId(template, position, position).Returns(ZoneKey);
        return new SubZoneManager(mockWorld.Object, Mock.Of<IZoneManager>().Object);
    }

    private static WorldInstance World(WorldTemplate template)
    {
        var world = new WorldInstance(template, 0, true, 0);
        // This world has no runtime services for its finalizer to shut down
        GC.SuppressFinalize(world);
        return world;
    }
}
