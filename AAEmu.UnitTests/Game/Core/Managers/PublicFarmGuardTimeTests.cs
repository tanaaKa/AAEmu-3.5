using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.CommonFarm.Static;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.World;

using DoodadGroups = AAEmu.Game.Models.Game.CommonFarm.DoodadGroups;

namespace AAEmu.UnitTests.Game.Core.Managers;

[NotInParallel]
public class PublicFarmGuardTimeTests
{
    private const uint TwoHours = 1;
    private const uint NoTimeOfItsOwn = 2;

    private static readonly DateTime s_plantTime = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly FieldInfo s_instanceField = typeof(Singleton<CommonFarmGameData>)
        .GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;

    private object _previousInstance;

    [Before(Test)]
    public void Setup()
    {
        var gameData = new CommonFarmGameData();
        typeof(CommonFarmGameData).GetField("_doodadGroups", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(gameData,
            new Dictionary<uint, DoodadGroups>
            {
                [TwoHours] = new() { Id = TwoHours, GuardOnFieldTime = 7200 },
                [NoTimeOfItsOwn] = new() { Id = NoTimeOfItsOwn, GuardOnFieldTime = 0 }
            });
        _previousInstance = s_instanceField.GetValue(null);
        s_instanceField.SetValue(null, gameData);
    }

    [After(Test)]
    public void Teardown() => s_instanceField.SetValue(null, _previousInstance);

    [Test]
    [Arguments(-1, true)]
    [Arguments(0, false)]
    [Arguments(1, false)]
    public async Task IsProtected_AtTheDeadline_Ends(int ticksFromDeadline, bool expected)
    {
        var now = s_plantTime.AddHours(2).AddTicks(ticksFromDeadline);

        await Assert.That(PublicFarmManager.IsProtected(Plant(s_plantTime, TwoHours), now)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(NoTimeOfItsOwn, 23, true)]
    [Arguments(NoTimeOfItsOwn, 25, false)]
    [Arguments(99u, 23, true)]
    [Arguments(99u, 25, false)]
    public async Task IsProtected_GroupWithoutATime_LastsADay(uint group, int hours, bool expected)
    {
        await Assert.That(PublicFarmManager.IsProtected(Plant(s_plantTime, group), s_plantTime.AddHours(hours))).IsEqualTo(expected);
    }

    [Test]
    public async Task PublicFarmTick_ReleasesOnlyPlantsOfAFarmWhoseTimeIsOver()
    {
        var world = new WorldInstance(new WorldTemplate(), 1, true, 0);
        // This world has no runtime services for its finalizer to shut down
        GC.SuppressFinalize(world);
        world.SpawnManager = new SpawnManager(world);
        var worldManager = Mock.Of<IWorldManager>();
        worldManager.GetWorld(WorldManager.DefaultInstanceId).Returns(world);
        var manager = new PublicFarmManager(Mock.Of<ITaskManager>().Object, worldManager.Object, Mock.Of<ISubZoneManager>().Object);

        var now = DateTime.UtcNow;
        var expired = Plant(now.AddHours(-3), TwoHours);
        var expiredDay = Plant(now.AddDays(-2), NoTimeOfItsOwn);
        var guarded = Plant(now.AddHours(-1), TwoHours);
        var guardedDay = Plant(now.AddHours(-20), NoTimeOfItsOwn);
        var outside = Plant(now.AddDays(-9), TwoHours, FarmType.Invalid);
        foreach (var plant in new[] { expired, expiredDay, guarded, guardedDay, outside })
            world.SpawnManager.AddPlayerDoodad(plant);

        manager.PublicFarmTick();

        foreach (var plant in new[] { expired, expiredDay })
        {
            await Assert.That(plant.OwnerId).IsEqualTo(0u);
            await Assert.That(plant.OwnerType).IsEqualTo(DoodadOwnerType.System);
            await Assert.That(plant.FarmType).IsEqualTo(FarmType.Invalid);
        }
        await Assert.That(world.SpawnManager.GetAllPlayerDoodads()).IsEquivalentTo(new[] { guarded, guardedDay, outside });
        foreach (var plant in new[] { guarded, guardedDay, outside })
            await Assert.That(plant.OwnerId).IsEqualTo(42u);
    }

    private static Doodad Plant(DateTime plantTime, uint group, FarmType farmType = FarmType.Farm)
    {
        return new Doodad
        {
            PlantTime = plantTime,
            FarmType = farmType,
            OwnerId = 42,
            OwnerType = DoodadOwnerType.Character,
            Template = new DoodadTemplate { GroupId = group }
        };
    }
}
