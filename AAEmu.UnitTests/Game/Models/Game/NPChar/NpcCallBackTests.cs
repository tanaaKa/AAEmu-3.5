using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Models.Game.NPChar;

/// <summary>A quest that summons its monster brings it back when it was killed just before</summary>
[NotInParallel]
public class NpcCallBackTests
{
    private const uint Janimon = 10886;

    private readonly WorldInstance _world = new(new WorldTemplate(), 0, true, 1);

    private readonly FieldInfo _worldManagerInstance = typeof(Singleton<WorldManager>)
        .GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _previousWorldManager;

    [Before(Test)]
    public void Setup()
    {
        _world.SpawnManager = new SpawnManager(_world);
        var worlds = new WorldManager(null, null, null, null, null);
        typeof(WorldManager).GetField("_worlds", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(worlds, new ConcurrentDictionary<uint, WorldInstance> { [1] = _world });
        _previousWorldManager = _worldManagerInstance.GetValue(null);
        _worldManagerInstance.SetValue(null, worlds);
    }

    [After(Test)]
    public void TearDown() => _worldManagerInstance.SetValue(null, _previousWorldManager);

    [Test]
    [Arguments(0f, 1)] // Alive nearby
    [Arguments(500f, 0)] // Killed, but its place is too far away
    public async Task CallBackNpc_AliveOrFarAway_ChangesNothing(float x, int hp)
    {
        var npc = AddNpc(AddPlace(x), 10, hp);
        npc.Respawn = DateTime.UtcNow.AddSeconds(89);
        _world.SpawnManager.AddRespawn(npc);

        await Assert.That(_world.SpawnManager.CallBackNpc(Janimon, Vector3.Zero, 100f)).IsFalse();
        await Assert.That(npc.Spawner.IsPlaceTaken(npc)).IsTrue();
        await Assert.That(IsDueBack(npc)).IsTrue();
    }

    [Test]
    public async Task CallBack_Killed_CorpseGivesUpItsPlaceAndItsRespawn()
    {
        var corpse = AddNpc(AddPlace(0f), 10, 0);
        corpse.Respawn = DateTime.UtcNow.AddSeconds(89);
        _world.SpawnManager.AddRespawn(corpse);

        corpse.Spawner.CallBack();

        await Assert.That(corpse.Spawner.IsPlaceTaken(corpse)).IsFalse();
        await Assert.That(IsDueBack(corpse)).IsFalse();
        await Assert.That(_world.GetNpc(corpse.ObjId)).IsSameReferenceAs(corpse);
    }

    private bool IsDueBack(Npc npc) =>
        ((HashSet<GameObject>)typeof(SpawnManager).GetProperty("Respawns", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(_world.SpawnManager)!).Contains(npc);

    private NpcSpawner AddPlace(float x)
    {
        var spawner = new NpcSpawner
        {
            Id = 12092,
            UnitId = Janimon,
            NpcSpawnerIds = [12092],
            Position = new WorldSpawnPosition { X = x },
            Template = new NpcSpawnerTemplate(12092, Janimon) { MaxPopulation = 1 },
            ParentWorld = _world
        };
        _world.SpawnManager.AddNpcSpawner(spawner);
        return spawner;
    }

    private Npc AddNpc(NpcSpawner spawner, uint objId, int hp)
    {
        var npc = new Npc { ObjId = objId, TemplateId = Janimon, Hp = hp, ParentWorld = _world, Spawner = spawner };
        _world.AddObject(npc);
        spawner.SpawnedNpcs.GetOrAdd(spawner.SpawnerId, static _ => []).Add(npc);
        return npc;
    }
}
