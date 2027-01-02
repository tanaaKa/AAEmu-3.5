using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.UnitTests.Game.Core.Managers.World;

[NotInParallel]
public class SpawnManagerTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
    private const uint Guard = 4_000_001;
    private const uint Smith = 4_000_002;
    private const uint Unknown = 4_000_003;
    private const uint GuardSpawner = 5_000_001;

    private readonly FieldInfo _worldManagerInstance = typeof(Singleton<WorldManager>).GetField("s_instance", Hidden)!;
    private readonly FieldInfo _npcManagerInstance = typeof(Singleton<NpcManager>).GetField("s_instance", Hidden)!;
    private object _previousWorldManager;
    private object _previousNpcManager;

    [Before(Test)]
    public void Setup()
    {
        // Spawner 1 is the pattern for npcs that a GM calls
        NpcGameData.Instance.AddNpcSpawner(new NpcSpawnerTemplate(1, 1));
        foreach (var (spawner, npc) in new[] { (GuardSpawner, Guard), (GuardSpawner + 1, Guard), (GuardSpawner + 2, Smith) })
        {
            var template = new NpcSpawnerTemplate(spawner, npc);
            NpcGameData.Instance.AddNpcSpawner(template);
            NpcGameData.Instance.AddMemberAndSpawnerTemplateIds(template.Npcs[0]);
        }

        var npcs = new NpcManager(null, null, null, null, null);
        var templates = (Dictionary<uint, NpcTemplate>)typeof(NpcManager).GetProperty("Templates", Hidden)!.GetValue(npcs)!;
        templates[Guard] = new NpcTemplate { Id = Guard };
        templates[Smith] = new NpcTemplate { Id = Smith };

        _previousWorldManager = _worldManagerInstance.GetValue(null);
        _previousNpcManager = _npcManagerInstance.GetValue(null);
        _worldManagerInstance.SetValue(null, new WorldManager(null, null, null, null, null));
        _npcManagerInstance.SetValue(null, npcs);
    }

    [After(Test)]
    public void TearDown()
    {
        _worldManagerInstance.SetValue(null, _previousWorldManager);
        _npcManagerInstance.SetValue(null, _previousNpcManager);
    }

    private static SpawnManager CreateManager()
    {
        var template = new WorldTemplate { Name = "test_world", CellX = 1, CellY = 1, ZoneKeyByRegions = new uint[16, 16] };
        return new SpawnManager(new WorldInstance(template, 0, true, 1));
    }

    private static NpcSpawner Place(uint npc, float x, float y) =>
        new() { UnitId = npc, Position = new WorldSpawnPosition { X = x, Y = y, Z = 10f } };

    private static List<NpcSpawner> Registered(SpawnManager manager) =>
        manager.GetAllSpawners().Values.SelectMany(spawners => spawners).ToList();

    /// <summary>The entries of the spawn files have the id 0, so they once were taken for npcs that a GM calls and no npc appeared</summary>
    [Test]
    public async Task LoadNpcSpawns_EntriesWithoutAnId_AreRegistered()
    {
        var folder = Directory.CreateTempSubdirectory("npc_spawns");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder.FullName, "npc_spawns.json"), $$"""
                [
                    { "Id": 0, "Count": 1, "UnitId": {{Guard}}, "Position": { "X": 100, "Y": 100, "Z": 10, "Yaw": 90 } },
                    { "Id": 0, "Count": 1, "UnitId": {{Guard}}, "Position": { "X": 100, "Y": 100, "Z": 10, "Yaw": 0 } },
                    { "Id": 0, "Count": 1, "UnitId": {{Guard}}, "Position": { "X": 101, "Y": 101, "Z": 10, "Yaw": 90 } },
                    { "Id": 0, "Count": 1, "UnitId": {{Guard}}, "Position": { "X": 100, "Y": 100, "Z": 20, "Yaw": 90 } },
                    { "Id": 0, "Count": 1, "UnitId": {{Smith}}, "Position": { "X": 101, "Y": 101, "Z": 10, "Yaw": 90 } },
                    { "Id": 0, "Count": 1, "UnitId": {{Unknown}}, "Position": { "X": 200, "Y": 200, "Z": 10, "Yaw": 90 } },
                    { "Id": 7, "Count": 1, "UnitId": {{Smith}}, "Position": { "X": 300, "Y": 300, "Z": 10, "Yaw": 90 } }
                ]
                """);
            var manager = CreateManager();

            typeof(SpawnManager).GetMethod("LoadNpcSpawns", Hidden)!.Invoke(manager, [folder.FullName]);

            var registered = Registered(manager);
            // Two for each guard as it has two spawners, none for the second entry on the same spot and none for the unknown npc
            await Assert.That(registered.Select(spawner => (spawner.UnitId, spawner.Position.X, spawner.Position.Z))).IsEquivalentTo(new[]
            {
                (Guard, 100f, 10f), (Guard, 100f, 10f), (Guard, 101f, 10f), (Guard, 101f, 10f), (Guard, 100f, 20f), (Guard, 100f, 20f),
                (Smith, 101f, 10f), (Smith, 300f, 10f)
            });
            await Assert.That(registered.TrueForAll(spawner => spawner.Template != null && spawner.SpawnableNpcs.Count > 0)).IsTrue();
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Test]
    public async Task AddNpcSpawner_CalledByAGm_IsReadyButNotRegistered()
    {
        var manager = CreateManager();
        var spawner = Place(Guard, 100f, 100f);

        manager.AddNpcSpawner(spawner);

        await Assert.That(Registered(manager)).IsEmpty();
        await Assert.That(spawner.Id).IsNotEqualTo(0u);
        await Assert.That(spawner.SpawnableNpcs.Single().MemberId).IsEqualTo(Guard);
    }

    /// <summary>Every npc without a place of its own once gave its kind another spawner, and 167 priestesses stood on one spot</summary>
    [Test]
    public async Task AddNpcSpawner_AfterAGmCalledTheSameNpc_AddsNoMoreSpawnersThanTheGameDataHas()
    {
        var manager = CreateManager();
        for (var i = 1; i <= 5; i++)
            manager.AddNpcSpawner(Place(Smith, 100f * i, 100f));

        manager.AddNpcSpawner(Place(Smith, 900f, 900f), isPlacement: true);

        await Assert.That(Registered(manager).Count).IsEqualTo(1);
    }

    [Test]
    public async Task HasNpcSpawnerNear_FollowsWhatIsRegistered()
    {
        var manager = CreateManager();
        manager.AddNpcSpawner(Place(Guard, 100f, 100f), isPlacement: true);

        await Assert.That(manager.HasNpcSpawnerNear(Guard, 100.05f, 100f, 10f)).IsTrue();
        await Assert.That(manager.HasNpcSpawnerNear(Guard, 101f, 99f, 10f)).IsFalse();
        await Assert.That(manager.HasNpcSpawnerNear(Guard, 100f, 100f, 20f)).IsFalse();
        await Assert.That(manager.HasNpcSpawnerNear(Guard, 103f, 100f, 10f)).IsFalse();
        await Assert.That(manager.HasNpcSpawnerNear(Smith, 100f, 100f, 10f)).IsFalse();

        await Assert.That(manager.TryRemoveNpcSpawnerNear(Guard, 100f, 100f)).IsTrue();

        await Assert.That(manager.HasNpcSpawnerNear(Guard, 100f, 100f, 10f)).IsFalse();
        await Assert.That(Registered(manager)).IsEmpty();
    }

    [Test]
    public async Task GetSpawnersNear_AfterAddingAndMoving_KnowsTheNewPlaces()
    {
        var manager = CreateManager();
        manager.AddNpcSpawner(Place(Smith, 100f, 100f), isPlacement: true);
        var smith = manager.GetSpawnersNear([(0, 0)]).Single();

        manager.AddNpcSpawner(Place(Smith, 5000f, 100f), isPlacement: true);
        await Assert.That(manager.GetSpawnersNear([NpcSpawnerMap.CellOf(5000f, 100f)]).Count).IsEqualTo(1);

        smith.Position.X = 3000f;
        manager.OnNpcSpawnersMoved();

        await Assert.That(manager.GetSpawnersNear([(0, 0)])).IsEmpty();
        await Assert.That(manager.GetSpawnersNear([NpcSpawnerMap.CellOf(3000f, 100f)]).Single()).IsSameReferenceAs(smith);
    }

    [Test]
    public async Task AddPlayerDoodad_FromSeveralThreads_KeepsThemAll()
    {
        var manager = new SpawnManager(null);

        await Task.WhenAll(Enumerable.Range(1, 8).Select(owner => Task.Run(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                var passing = new Doodad { OwnerId = 99 };
                manager.AddPlayerDoodad(passing);
                manager.AddPlayerDoodad(new Doodad { OwnerId = (uint)owner });
                _ = manager.GetPlayerDoodads((uint)owner);
                manager.RemovePlayerDoodad(passing);
            }
        })));

        await Assert.That(manager.GetAllPlayerDoodads().Count).IsEqualTo(4000);
        await Assert.That(manager.GetPlayerDoodads(3).Count).IsEqualTo(500);
        await Assert.That(manager.GetPlayerDoodads(99).Count).IsEqualTo(0);
    }

    [Test]
    public async Task PickNpc_TwoNpcsWithWeights_BothComeInTheirShare()
    {
        var template = new NpcSpawnerTemplate
        {
            Npcs =
            [
                new NpcSpawnerNpc { MemberId = Guard, MemberType = "Npc", Weight = 80f },
                new NpcSpawnerNpc { MemberId = Smith, MemberType = "Npc", Weight = 20f },
                new NpcSpawnerNpc { MemberId = Unknown, MemberType = "Npc", Weight = 0f }
            ]
        };

        var picks = Enumerable.Range(0, 4000).Select(_ => SpawnManager.PickNpc(template, Unknown)).ToList();

        await Assert.That(picks).DoesNotContain(Unknown);
        await Assert.That(picks.Count(id => id == Guard)).IsBetween(3000, 3400);
    }

    [Test]
    public async Task PickNpc_NoSpawner_TakesTheOneOfTheFile()
    {
        await Assert.That(SpawnManager.PickNpc(null, Guard)).IsEqualTo(Guard);
        await Assert.That(SpawnManager.PickNpc(new NpcSpawnerTemplate { Npcs = [] }, Guard)).IsEqualTo(Guard);
    }
}
