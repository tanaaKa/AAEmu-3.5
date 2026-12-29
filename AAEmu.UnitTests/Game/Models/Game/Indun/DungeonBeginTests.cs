using System.Collections;
using System.Reflection;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Indun;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Units.Static;
using AAEmu.Game.Models.Game.World;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Indun;

[NotInParallel]
public class DungeonBeginTests
{
    private const uint ZoneGroup = 47;

    private readonly List<(FieldInfo Field, object Before)> _replaced = [];
    private IndunManager _manager;

    [Before(Test)]
    public void Setup()
    {
        _manager = new IndunManager(Mock.Of<ITickManager>().Object, Mock.Of<IWorldManager>().Object, Mock.Of<IZoneManager>().Object, Mock.Of<ITeamManager>().Object);
        Replace(_manager);
        var zoneManager = new ZoneManager(Mock.Of<IWorldManager>().Object);
        var zones = typeof(ZoneManager).GetField("_zones", BindingFlags.Instance | BindingFlags.NonPublic)!;
        zones.SetValue(zoneManager, Activator.CreateInstance(zones.FieldType));
        Replace(zoneManager);
    }

    [After(Test)]
    public void Teardown()
    {
        foreach (var (field, before) in _replaced)
            field.SetValue(null, before);
    }

    [Test]
    public async Task PostUpdateCurrentHp_MonsterHurtByPlayer_CountsEverybodyInsideOnce()
    {
        var (player, dungeon, npc) = Enter(limit: 1);

        npc.PostUpdateCurrentHp(player, 100, 90);
        npc.PostUpdateCurrentHp(player, 90, 80);

        await Assert.That(dungeon.HasCounted(player.Id)).IsTrue();
        await Assert.That(_manager.CheckEntryAttemptCount(player.Id, ZoneGroup, dungeon._indunZone)).IsFalse();
    }

    [Test]
    public async Task PostUpdateCurrentHp_NoDamageByPlayers_CountsNobody()
    {
        var (player, dungeon, npc) = Enter(limit: 1);

        npc.PostUpdateCurrentHp(player, 100, 100);
        npc.PostUpdateCurrentHp(player, 80, 90);
        npc.PostUpdateCurrentHp(npc, 100, 90);
        npc.PostUpdateCurrentHp(new Npc { Name = "" }, 100, 90);
        npc.PostUpdateCurrentHp(player, 100, 90, KillReason.Unknown);

        await Assert.That(dungeon.HasCounted(player.Id)).IsFalse();
        await Assert.That(_manager.CheckEntryAttemptCount(player.Id, ZoneGroup, dungeon._indunZone)).IsTrue();
    }

    [Test]
    public async Task Begin_SharedWorld_CountsNobody()
    {
        var (player, dungeon, npc) = Enter(limit: 1, isSystem: true);

        npc.PostUpdateCurrentHp(player, 100, 90);

        await Assert.That(dungeon.HasCounted(player.Id)).IsFalse();
    }

    [Test]
    public async Task QueuePlayer_InAndOut_UsesUpNoEntryAndComesBackAfterTheLastOne()
    {
        var (player, dungeon, _) = Enter(limit: 1);

        for (var i = 0; i < 5; i++)
        {
            dungeon.EnterRequests.Clear();
            await Assert.That(dungeon.QueuePlayer(player)).IsTrue();
        }

        dungeon.Begin();
        dungeon.EnterRequests.Clear();
        await Assert.That(dungeon.QueuePlayer(player)).IsTrue();

        var (_, another, _) = Enter(limit: 1);
        await Assert.That(another.QueuePlayer(player)).IsFalse();
    }

    /// <summary>
    /// A dungeon of an unknown zone starts no loading, so its world can be put in by hand
    /// </summary>
    private static (Character Player, Dungeon Dungeon, Npc Npc) Enter(uint limit, bool isSystem = false, uint ticket = 0)
    {
        var npc = new Npc { ObjId = 200, Hp = 80 };
        var world = new WorldInstance(new WorldTemplate(), 0, true, npc.Transform.InstanceId);
        npc.ParentWorld = world;
        var zone = new IndunZone { ZoneGroupId = ZoneGroup, EnterCount = limit, ItemId = ticket };
        var dungeon = new Dungeon(zone, null, 0, null) { World = world, IsSystem = isSystem };
        typeof(Dungeon).GetField("_zoneInstanceId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(dungeon, new ZoneInstanceId(1, world.Id));
        world.DungeonInstance = dungeon;

        var player = new CharacterMock { Id = 5, ObjId = 105, Name = "Tester" };
        var characters = (IDictionary)typeof(WorldInstance).GetField("_characters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        characters[player.ObjId] = player;
        return (player, dungeon, npc);
    }

    private void Replace<T>(T instance) where T : class
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _replaced.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }
}
