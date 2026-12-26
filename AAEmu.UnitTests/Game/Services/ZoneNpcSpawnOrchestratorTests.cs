using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;
using AAEmu.Game.Services;

namespace AAEmu.UnitTests.Game.Services;

public class ZoneNpcSpawnOrchestratorTests
{
    [Test]
    public async Task PopulateAtLoad_QueuesOneSlotPerMaxPopulation_SkipsInactive()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);

        var active = BuildSpawner(spawnerId: 100, maxPopulation: 3, activationState: true);
        var inactive = BuildSpawner(spawnerId: 200, maxPopulation: 5, activationState: false);

        orchestrator.RegisterPlacement(active);
        orchestrator.RegisterPlacement(inactive);
        orchestrator.PopulateAtLoad();

        await Assert.That(orchestrator.PlacementCount).IsEqualTo(2);
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(3);
        await Assert.That(active.ZonePopulationManaged).IsTrue();
        await Assert.That(orchestrator.OwnsPlacement(100)).IsTrue();
    }

    [Test]
    public async Task EnqueueMinPopulationRespawn_QueuesOneSlot_WhenLiveBelowMin_AndCorpseStillListed()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);
        var spawner = BuildSpawner(spawnerId: 400, maxPopulation: 4, minPopulation: 4, activationState: true);
        orchestrator.RegisterPlacement(spawner);
        orchestrator.PopulateAtLoad();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(4);

        spawner.SpawnedNpcs[400] =
        [
            new Npc { TemplateId = 11999, Hp = 0 },
            new Npc { TemplateId = 11999, Hp = 100 },
            new Npc { TemplateId = 11999, Hp = 100 },
            new Npc { TemplateId = 11999, Hp = 100 },
        ];

        orchestrator.EnqueueMinPopulationRespawn(spawner);
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(5);
    }

    [Test]
    public async Task EnqueueRespawn_AddsSlotWhenBelowMaxPopulation()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);
        var spawner = BuildSpawner(spawnerId: 300, maxPopulation: 2, activationState: true);
        orchestrator.RegisterPlacement(spawner);
        orchestrator.PopulateAtLoad();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(2);

        lock (spawner.SpawnedNpcs)
        {
            spawner.SpawnedNpcs[300] = [new Npc { TemplateId = 11999 }];
        }

        orchestrator.EnqueueRespawn(spawner);
        await Assert.That(orchestrator.QueuedCount).IsGreaterThan(2);
    }

    [Test]
    public async Task EnqueueRespawn_DelayedSlot_WaitsUntilNotBeforeUtc()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);
        var spawner = BuildSpawner(spawnerId: 500, maxPopulation: 2, activationState: true);
        spawner.SpawnedNpcs[500] = [];
        orchestrator.RegisterPlacement(spawner);
        orchestrator.PopulateAtLoad();
        var initialQueued = orchestrator.QueuedCount;

        orchestrator.EnqueueRespawn(spawner, TimeSpan.FromHours(1));
        await Assert.That(orchestrator.QueuedCount).IsGreaterThan(initialQueued);

        var ticks = 0;
        while (ticks++ < 5)
            orchestrator.Tick();

        await Assert.That(orchestrator.QueuedCount).IsGreaterThan(initialQueued);
    }

    [Test]
    public async Task EnqueueMinPopulationRespawn_PlacementWithoutAMinimum_QueuesNothing()
    {
        var orchestrator = new ZoneNpcSpawnOrchestrator(new WorldInstance(new WorldTemplate { Name = "main_world", Id = 1 }, 0, true, 1));
        var spawner = BuildSpawner(spawnerId: 510, maxPopulation: 1, minPopulation: 0, activationState: true);
        orchestrator.RegisterPlacement(spawner);

        orchestrator.EnqueueMinPopulationRespawn(spawner);

        await Assert.That(orchestrator.QueuedCount).IsEqualTo(0);
    }

    [Test]
    public async Task EnqueueRespawn_SchedulesLookedAtMeanwhile_NothingOvertakesTheDelay()
    {
        var orchestrator = new ZoneNpcSpawnOrchestrator(new WorldInstance(new WorldTemplate { Name = "main_world", Id = 1 }, 0, true, 1));
        var spawner = BuildSpawner(spawnerId: 520, maxPopulation: 1, minPopulation: 0, activationState: true);
        spawner.SpawnedNpcs[520] = [new Npc { TemplateId = 11999, Hp = 100 }];
        orchestrator.RegisterPlacement(spawner);
        orchestrator.PopulateAtLoad();
        orchestrator.Tick();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(0);

        spawner.SpawnedNpcs[520] = [];
        orchestrator.EnqueueRespawn(spawner, TimeSpan.FromHours(1));
        for (var i = 0; i < ZoneNpcSpawnRules.ScheduleCheckIntervalTicks * 3; i++)
            orchestrator.Tick();

        await Assert.That(orchestrator.QueuedCount).IsEqualTo(1);
        await Assert.That(spawner.LivePopulationCount).IsEqualTo(0);
    }

    [Test]
    public async Task UnloadEmptyZones_NobodyCame_LeavesTheZoneEmptyUntilSomebodyDoes()
    {
        var orchestrator = new ZoneNpcSpawnOrchestrator(new WorldInstance(new WorldTemplate { Name = "main_world", Id = 1 }, 0, true, 1));
        var spawner = BuildSpawner(spawnerId: 530, maxPopulation: 1, minPopulation: 0, activationState: true, zoneKey: 129);
        spawner.SpawnedNpcs[530] = [new Npc { TemplateId = 11999, Hp = 100, Spawner = spawner }];
        orchestrator.RegisterPlacement(spawner);
        orchestrator.PopulateZone(129);
        orchestrator.Tick();

        await Assert.That(orchestrator.UnloadEmptyZones(DateTime.UtcNow.AddMinutes(-5), 10)).IsEqualTo(0);
        await Assert.That(orchestrator.UnloadEmptyZones(DateTime.UtcNow.AddMinutes(1), 10)).IsEqualTo(1);
        for (var i = 0; i < ZoneNpcSpawnRules.ScheduleCheckIntervalTicks * 2; i++)
            orchestrator.Tick();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(0);

        orchestrator.PopulateZone(129);
        for (var i = 0; i < ZoneNpcSpawnRules.ScheduleCheckIntervalTicks && orchestrator.QueuedCount == 0; i++)
            orchestrator.Tick();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(1);
    }

    [Test]
    public async Task PopulateZone_AnnouncesOnlyThatZone_Once()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);

        var halcyona = BuildSpawner(spawnerId: 600, maxPopulation: 2, activationState: true, zoneKey: 129);
        var solzreed = BuildSpawner(spawnerId: 700, maxPopulation: 3, activationState: true, zoneKey: 179);
        orchestrator.RegisterPlacement(halcyona);
        orchestrator.RegisterPlacement(solzreed);

        await Assert.That(orchestrator.PopulateZone(129)).IsTrue();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(2);
        await Assert.That(orchestrator.IsZonePopulated(129)).IsTrue();
        await Assert.That(orchestrator.IsZonePopulated(179)).IsFalse();

        // A second announcement of the same zone must not duplicate its slots.
        await Assert.That(orchestrator.PopulateZone(129)).IsFalse();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(2);

        await Assert.That(orchestrator.PopulateZone(179)).IsTrue();
        await Assert.That(orchestrator.QueuedCount).IsEqualTo(5);
    }

    [Test]
    public async Task Tick_DoesNotPopulateWholeWorldByItself()
    {
        var template = new WorldTemplate { Name = "main_world", Id = 1 };
        var world = new WorldInstance(template, 0, true, 1);
        var orchestrator = new ZoneNpcSpawnOrchestrator(world);
        orchestrator.RegisterPlacement(BuildSpawner(spawnerId: 800, maxPopulation: 4, activationState: true, zoneKey: 129));

        orchestrator.Tick();

        await Assert.That(orchestrator.QueuedCount).IsEqualTo(0);
        await Assert.That(orchestrator.IsZonePopulated(129)).IsFalse();
    }

    private static NpcSpawner BuildSpawner(uint spawnerId, int maxPopulation, bool activationState, int minPopulation = 1,
        uint zoneKey = 0)
    {
        var npcLine = new NpcSpawnerNpc(spawnerId, 11999);
        var spawnerTemplate = new NpcSpawnerTemplate(spawnerId)
        {
            MaxPopulation = (uint)maxPopulation,
            MinPopulation = (uint)minPopulation,
            ActivationState = activationState,
            Npcs = [npcLine]
        };
        var spawner = new NpcSpawner
        {
            SpawnerId = spawnerId,
            UnitId = 11999,
            Template = spawnerTemplate,
            NpcSpawnerIds = [spawnerId],
            Position = new WorldSpawnPosition { ZoneId = zoneKey }
        };
        spawner.InitializeSpawnableNpcs(spawnerTemplate);
        return spawner;
    }
}