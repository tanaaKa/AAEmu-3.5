using System.Numerics;
using AAEmu.Commons.Exceptions;
using AAEmu.Commons.IO;
using AAEmu.Commons.Utils;
using AAEmu.Commons.Utils.DB;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.CommonFarm.Static;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.Game.Gimmicks;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Slaves;
using AAEmu.Game.Models.Game.Transfers;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;
using AAEmu.Game.Services;
using AAEmu.Game.Utils;

using NLog;
// ReSharper disable ChangeFieldTypeToSystemThreadingLock

namespace AAEmu.Game.Core.Managers.World;

public class SpawnManager(WorldInstance parentWorld)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private bool _loaded;

    /// <summary>True once all spawners of the world are known</summary>
    public bool IsLoaded => _loaded;

    /// <summary>
    /// WorldInstance that owns this spawn manager
    /// </summary>
    private WorldInstance World { get; } = parentWorld;

    private bool _work = true;
    private readonly object _lock = new();
    private readonly object _lockSpawner = new();
    private HashSet<GameObject> Respawns { get; } = [];
    private HashSet<GameObject> Despawns { get; } = [];
    private readonly HashSet<Npc> _effectDespawns = [];

    private Dictionary<uint, List<NpcSpawner>> NpcSpawners { get; } = []; // (idx, List<NpcSpawner>)
    private NpcSpawnerMap _npcSpawnerMap; // Null when a spawner came or went since it was made
    private readonly Dictionary<uint, List<NpcSpawner>> _spawnersOfNpc = []; // <npc template id, the entries of NpcSpawners for it>
    private Dictionary<uint, List<NpcSpawner>> NpcEventSpawners { get; } = []; // (idx, List<NpcSpawner>)
    private Dictionary<uint, DoodadSpawner> DoodadSpawners { get; } = [];
    private Dictionary<uint, TransferSpawner> TransferSpawners { get; } = [];
    private Dictionary<uint, GimmickSpawner> GimmickSpawners { get; } = [];
    private Dictionary<uint, SlaveSpawner> SlaveSpawners { get; } = [];
    private List<Doodad> PlayerDoodads { get; } = [];
    private readonly Lock _playerDoodadsLock = new();

    private uint _nextId = 1u;
    // Shared across all SpawnManager instances — all write into the global NpcGameData singleton
    private static uint s_fakeSpawnerId = 9000001u;

    public List<Task> SpawnTasks { get; init; } = [];

    /// <summary>True when an authored <c>spawnerId</c> from <c>npc_spawners.g</c> is already registered.</summary>
    public bool HasClientSpawnerId(uint spawnerId) =>
        NpcSpawners.Values.SelectMany(s => s).Any(s => s.SpawnerId == spawnerId);

    /// <summary>
    /// True when an entry of a spawn file has nothing to add. A placement of <c>npc_spawners.g</c> covers everything within 2 m.
    /// Another entry only covers its own spot, as guards stand side by side and floors lie above each other.
    /// </summary>
    public bool HasNpcSpawnerNear(uint unitId, float worldX, float worldY, float worldZ)
    {
        // Asked for every entry of the spawn files, going through all spawners each time took longer than the rest of the loading
        foreach (var spawner in _spawnersOfNpc.GetValueOrDefault(unitId, []))
        {
            var isClientPlacement = spawner.HasDesignerPlacementFrame;
            var tolerance = isClientPlacement ? 2f : 0.1f;
            if (MathF.Abs(spawner.Position.X - worldX) < tolerance && MathF.Abs(spawner.Position.Y - worldY) < tolerance &&
                (isClientPlacement || MathF.Abs(spawner.Position.Z - worldZ) < 1f))
                return true;
        }

        return false;
    }

    /// <summary>Remove a json/manual spawner at XY when client placement must win (reload/tools).</summary>
    public bool TryRemoveNpcSpawnerNear(uint unitId, float worldX, float worldY, float tolerance = 2f)
    {
        lock (NpcSpawners)
        {
            var removed = false;
            foreach (var key in NpcSpawners.Keys.ToList())
            {
                var list = NpcSpawners[key];
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    var spawner = list[i];
                    if (spawner.UnitId != unitId)
                        continue;
                    if (MathF.Abs(spawner.Position.X - worldX) < tolerance
                        && MathF.Abs(spawner.Position.Y - worldY) < tolerance)
                    {
                        list.RemoveAt(i);
                        _spawnersOfNpc.GetValueOrDefault(unitId)?.Remove(spawner);
                        removed = true;
                    }
                }

                if (list.Count == 0)
                    NpcSpawners.Remove(key);
            }

            if (removed)
                _npcSpawnerMap = null;
            return removed;
        }
    }

    private int CountNpcSpawnersByPlacementSource(bool designerFromClientG) =>
        NpcSpawners.Values.SelectMany(list => list).Count(s => s.HasDesignerPlacementFrame == designerFromClientG);

    /// <summary>
    /// Puts spawners on the list that players wake up
    /// </summary>
    private void RegisterNpcSpawners(uint key, List<NpcSpawner> spawners)
    {
        if (!NpcSpawners.TryAdd(key, spawners))
            return;

        foreach (var spawner in spawners)
        {
            if (!_spawnersOfNpc.TryGetValue(spawner.UnitId, out var ofNpc))
                _spawnersOfNpc[spawner.UnitId] = ofNpc = [];
            ofNpc.Add(spawner);
        }

        _npcSpawnerMap = null;
    }

    /// <summary>
    /// Adds an NPC spawner to the manager.
    /// </summary>
    /// <param name="npcSpawner"></param>
    /// <param name="isPlacement">True for a fixed place in the world that spawns whenever a player is near, false for a NPC that a GM calls once</param>
    public void AddNpcSpawner(NpcSpawner npcSpawner, bool isPlacement = false)
    {
        lock (NpcSpawners)
        {
            // Manual/GM spawners (Id=0, no template) must spawn immediately at their
            // requested position. Pre-authored world spawner templates can carry long
            // spawn delays and are cloned separately below, so do not route manual
            // spawns through those templates.
            // The places in the spawn files have no id either, they come with isPlacement.
            if (!isPlacement && npcSpawner.Id == 0 && npcSpawner.Template == null)
            {
                var id = s_fakeSpawnerId++;
                var template = Helpers.Clone(NpcGameData.Instance.GetNpcSpawnerTemplate(1));
                template.Id = id;
                template.MaxPopulation = 1;
                template.MinPopulation = 0;
                template.StartTime = 0;
                template.EndTime = 0;
                template.DestroyTime = 0;
                template.SpawnDelayMin = 0;
                template.SpawnDelayMax = 0;
                template.ActivationState = true;
                template.SuspendSpawnCount = 0;

                var tmpNpc = new NpcSpawnerNpc
                {
                    Position = npcSpawner.Position,
                    MemberId = npcSpawner.UnitId,
                    Id = id,
                    MemberType = "Npc",
                    Weight = 1f,
                    NpcSpawnerTemplateId = id
                };
                template.Npcs = [tmpNpc];

                npcSpawner.ParentWorld = World;
                npcSpawner.Id = id;
                npcSpawner.SpawnerId = id;
                npcSpawner.NpcSpawnerIds = [id];
                npcSpawner.Template = template;
                npcSpawner.InitializeSpawnableNpcs(template);

                // Not added to the spawners of this NPC, every place that is added later would make one NPC more with each of them
                NpcGameData.Instance.AddNpcSpawnerNpc(tmpNpc);
                NpcGameData.Instance.AddNpcSpawner(template);
                // GM/ad-hoc spawns are one-shot objects: Spawn.cs calls SpawnAll() directly.
                // Do not register them in the ticked spawner list, otherwise the spawner's
                // radius/count update can despawn the NPC on the next tick before the
                // caller (or a GM command) has a chance to locate it.
                return;
            }

            if (npcSpawner.NpcSpawnerIds is [0])
                npcSpawner.NpcSpawnerIds = [];

            // check for manually entered NpcSpawnerId
            if (npcSpawner.NpcSpawnerIds.Count == 0)
            {
                var gameDataNpcSpawnerIds = NpcGameData.Instance.GetSpawnerIds(npcSpawner.UnitId);
                var spawners = new List<NpcSpawner>();
                if (gameDataNpcSpawnerIds == null || gameDataNpcSpawnerIds.Count == 0)
                {
                    // No pre-defined spawner found, create a new one
                    Logger.Trace($"SpawnerIds for Npc={npcSpawner.UnitId} doesn't exist");
                    Logger.Trace($"Generate Spawner for Npc={npcSpawner.UnitId}...");
                    var id = s_fakeSpawnerId;
                    npcSpawner.ParentWorld = World;
                    npcSpawner.NpcSpawnerIds.Add(id);
                    npcSpawner.Id = id;
                    var tmpTemplate = NpcGameData.Instance.GetNpcSpawnerTemplate(1); // id=1 Test Warrior
                    npcSpawner.Template = Helpers.Clone(tmpTemplate);
                    npcSpawner.Template.Id = id;

                    var tmpNpc = new NpcSpawnerNpc
                    {
                        Position = npcSpawner.Position,
                        MemberId = npcSpawner.UnitId,
                        Id = id,
                        MemberType = "Npc",
                        Weight = 1f,
                        NpcSpawnerTemplateId = id
                    };
                    npcSpawner.Template.Npcs = [tmpNpc];
                    NpcGameData.Instance.AddNpcSpawnerNpc(tmpNpc);
                    NpcGameData.Instance.AddMemberAndSpawnerTemplateIds(tmpNpc);
                    NpcGameData.Instance.AddNpcSpawner(npcSpawner.Template);
                    s_fakeSpawnerId++;
                }
                else
                {
                    // There were spawners found in the game data that define this NPC
                    foreach (var id in gameDataNpcSpawnerIds)
                    {
                        var spawner = NpcSpawner.Clone(npcSpawner);
                        var template = NpcGameData.Instance.GetNpcSpawnerTemplate(id);
                        spawner.ParentWorld = World;
                        spawner.InitializeSpawnableNpcs(template);
                        spawner.NpcSpawnerIds.Add(id);
                        spawner.Id = _nextId;
                        spawner.SpawnerId = id;
                        spawner.Template = template;
                        foreach (var n in spawner.Template.Npcs)
                        {
                            n.Position = spawner.Position;
                        }

                        spawners.Add(spawner);
                        _nextId++;
                    }
                }

                RegisterNpcSpawners(_nextId, spawners);
            }
            else if (npcSpawner is { Template: not null, SpawnableNpcs.Count: > 0 })
            {
                // Client npc_spawners.g (and similar): template already filled; tick via ActiveRegionTick.
                npcSpawner.ParentWorld = World;
                if (npcSpawner.SpawnerId == 0 && npcSpawner.NpcSpawnerIds.Count > 0)
                    npcSpawner.SpawnerId = npcSpawner.NpcSpawnerIds[0];
                // The current number belongs to the entry before this one
                RegisterNpcSpawners(++_nextId, [npcSpawner]);
            }
            else
            {
                // Load NPC Spawns for Events
                var spawners = new List<NpcSpawner>();
                foreach (var id in npcSpawner.NpcSpawnerIds)
                {
                    npcSpawner.Id = id;
                    npcSpawner.Template = new NpcSpawnerTemplate(id, npcSpawner.UnitId);
                    npcSpawner.ParentWorld = World;
                    foreach (var n in npcSpawner.Template.Npcs)
                    {
                        n.Position = npcSpawner.Position;
                    }
                }

                spawners.Add(npcSpawner);
                NpcEventSpawners.TryAdd(_nextId, spawners);
                _nextId++;
            }
        }
    }

    /// <summary>
    /// Spawn all Npcs for this world template into this instance
    /// </summary>
    // ReSharper disable once UnusedMember.Local
    private void SpawnAllNpcs()
    {
        var spawnStartTime = DateTime.UtcNow;
        Logger.Info($"Spawning {NpcSpawners.Count} NPC spawners in world {World}");
        var count = 0;
        foreach (var spawners in NpcSpawners.Values)
        {
            foreach (var spawner in spawners)
            {
                if (spawner.Template == null)
                {
                    Logger.Warn($"Templates not found for Npc templateId {spawner.UnitId} in world {World}");
                }
                else
                {
                    spawner.Update();
                    count++;
                    if (count % 5000 == 0)
                    {
                        Logger.Debug($"{count} NPC spawners spawned in world {World}");
                    }
                }
            }
        }
        Logger.Info($"{count} NPC spawners spawned in world {World} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
    }

    /// <summary>
    /// Despawns all Npcs and Doodads in this instance
    /// </summary>
    /// <returns></returns>
    public int DeSpawnAll()
    {
        var res = 0;
        // NPCs
        foreach (var npc in World.GetAllNpcs().ToList())
            try
            {
                if (npc.Spawner != null)
                {
                    npc.Spawner.RespawnTime = 9999999;
                    npc.Spawner.DoDespawn(npc);
                }
                else
                {
                    npc.Delete();
                }

                res++;
            }
            catch
            {
                //
            }

        // Doodads
        foreach (var doodad in World.GetAllDoodads().ToList())
            try
            {
                if (doodad.Spawner != null)
                {
                    doodad.Spawner.RespawnTime = 9999999;
                    doodad.Spawner.Despawn(doodad);
                }
                else
                {
                    doodad.IsPersistent = false; // Don't force additional deletes by detaching the doodad from the save system
                    doodad.Delete();
                }

                res++;
            }
            catch
            {
                //
            }

        foreach (var mate in World.GetAllMates().ToList())
            try
            {
                mate.Delete();
                res++;
            }
            catch
            {
                //
            }

        foreach (var slave in World.GetAllSlaves().ToList())
            try
            {
                slave.Delete();
                res++;
            }
            catch
            {
                //
            }

        return res;
    }

    /// <summary>
    /// Load spawn data and spawns persistent objects
    /// </summary>
    public void Load()
    {
        if (_loaded)
            return;

        lock (Respawns) Respawns.Clear();
        lock (Despawns)
        {
            Despawns.Clear();
            _effectDespawns.Clear();
        }
        lock (NpcSpawners)
        {
            NpcSpawners.Clear();
            NpcEventSpawners.Clear();
            _spawnersOfNpc.Clear();
            _npcSpawnerMap = null;
        }
        DoodadSpawners.Clear();
        TransferSpawners.Clear();
        GimmickSpawners.Clear();
        SlaveSpawners.Clear();
        PlayerDoodads.Clear();

        Logger.Info($"Loading spawn data for {World} ...");
        var worldPath = Path.Combine(FileManager.AppPath, "Data", "Worlds", World.Template.Name);

        // NPC spawn: client npc_spawners.g (Zones) first; npc_spawns.json fills the rest.
        Logger.Debug($"Loading NPC spawn data for {World} ...");
        ClientNpcSpawnerLoader.LoadNpcSpawners(this, World);
        // Placements are announced per zone when a player enters it (ZoneNpcSpawnOrchestrator.PopulateZone), like the
        // zone host loading npc_spawners.g for a zone — not all 25 000 placements at boot.

        _ = LoadNpcSpawns(worldPath);
        var clientG = World.ZoneNpcSpawn is { PlacementCount: > 0 } zoneOrchestrator
            ? zoneOrchestrator.PlacementCount
            : CountNpcSpawnersByPlacementSource(designerFromClientG: true);
        var jsonFallback = CountNpcSpawnersByPlacementSource(designerFromClientG: false);
        Logger.Info(
            "NPC spawn pipeline for {0}: {1} npc_spawners.g → npc.xml → AiPathHandler; {2} npc_spawns.json fallback",
            World, clientG, jsonFallback);

        // Load Doodad spawns
        Logger.Debug($"Loading Doodad spawn data for {World} ...");
        _ = LoadDoodadSpawns(worldPath);

        // World editor changes (moved/removed/added spawn points), kept in their own file so the spawn files above
        // are never rewritten. Applied before anything spawns.
        if (World.Template.Id == WorldManager.DefaultWorldTemplateId)
            AAEmu.Game.Services.WorldEditor.WorldEditorStore.ApplySaved(this, World);

        // Load Transfers
        Logger.Debug($"Loading Transfer spawn data for {World} ...");
        _ = LoadTransferSpawns(worldPath);

        // Load Gimmicks
        Logger.Debug($"Loading Gimmick spawn data for {World} ...");
        _ = LoadGimmickSpawns(worldPath);

        // Load Slaves
        Logger.Debug($"Loading Slave spawn data for {World} ...");
        _ = LoadSlaveSpawns(worldPath);

        // Spawn persistent doodads (main_world only)
        if (World.Template.Id == WorldManager.DefaultWorldTemplateId)
        {
            // Load player housing data
            Logger.Info($"Loading player housing for {World}");
            HousingManager.Instance.LoadPlayerHousing(World);
            HousingManager.Instance.SpawnAll(); // Houses need to be spawned before doodads
            DonationObjects.Instance.Load();
            ResidentManager.Instance.Load();
            
            Logger.Info($"Loading persistent doodads for {World}");
            var doodadsSpawned = 0;

            // Load furniture and bound doodads
            doodadsSpawned += SpawnPersistentDoodads(DoodadOwnerType.Housing);
            // Reconcile bound doodads: spawn any missing from DB, remove duplicates
            if (AppConfiguration.Instance.World.UsePersistentHouseDoodads)
                HousingManager.Instance.ReconcileBoundDoodads();
            // Load plants/packs and everything else that was placed into the world by players
            doodadsSpawned += SpawnPersistentDoodads(DoodadOwnerType.System);
            doodadsSpawned += SpawnPersistentDoodads(DoodadOwnerType.Character);
            Logger.Info($"{doodadsSpawned} doodads loaded in {World}.");
        }

        // Start timers
        var respawnThread = new Thread(CheckRespawns) { Name = $"RespawnThread_{World.Id}_{World.Template.Id}" };
        respawnThread.Start();

        _loaded = true;
    }

    private bool LoadNpcSpawns(string worldPath)
    {
        string[] npcFiles;
        try
        {
            npcFiles = Directory.GetFiles(worldPath, "npc_spawns*.json");
        }
        catch (Exception)
        {
            return false;
        }
        npcFiles = ReverseSpawnFiles(npcFiles);
        var clientSpawnerZones = ClientNpcSpawnerLoader.Enabled
            ? ClientNpcSpawnerLoader.DiscoverZonesWithClientSpawners(World)
            : [];
        foreach (var jsonFileName in npcFiles)
        {
            if (!File.Exists(jsonFileName))
            {
                Logger.Info($"World {World} is missing {Path.GetFileName(jsonFileName)}");
                continue;
            }
            var contents = FileManager.GetFileContents(jsonFileName);
            if (string.IsNullOrWhiteSpace(contents))
            {
                Logger.Warn($"File {jsonFileName} is empty.");
                continue;
            }
            if (JsonHelper.TryDeserializeObject(contents, out List<NpcSpawner> npcSpawnersFromFile, out _))
            {
                var areas = NpcSpawnArea.MakeAreas(npcSpawnersFromFile, NpcGameData.Instance.GetNpcSpawnerTemplates());
                if (areas > 0)
                    Logger.Info($"{areas} places in {World} are areas that several kinds of monsters share");

                var entry = 0;
                foreach (var npcSpawnerFromFile in npcSpawnersFromFile)
                {
                    entry++;
                    npcSpawnerFromFile.ParentWorld = World;
                    if (npcSpawnerFromFile.PickFromSpawnerId > 0)
                        npcSpawnerFromFile.UnitId = PickNpc(NpcGameData.Instance.GetNpcSpawnerTemplate(npcSpawnerFromFile.PickFromSpawnerId), npcSpawnerFromFile.UnitId);

                    // Fallback only: designer patrols and placements already registered from npc_spawners.g.
                    if (PathWalkerRules.JsonPatrolSupersededByClient(npcSpawnerFromFile.FollowPath,
                            clientSpawnerZones, ClientNpcSpawnerLoader.Enabled))
                    {
                        Logger.Trace(
                            "Skipping json npc {0} with {1} — superseded by npc_spawners.g",
                            npcSpawnerFromFile.UnitId, npcSpawnerFromFile.FollowPath);
                        continue;
                    }

                    if (npcSpawnerFromFile is { SpawnerId: > 0, Area: null } && HasClientSpawnerId(npcSpawnerFromFile.SpawnerId))
                    {
                        Logger.Trace(
                            "Skipping json npc {0} — spawnerId {1} from npc_spawners.g",
                            npcSpawnerFromFile.UnitId, npcSpawnerFromFile.SpawnerId);
                        continue;
                    }

                    if (HasNpcSpawnerNear(npcSpawnerFromFile.UnitId, npcSpawnerFromFile.Position.X,
                            npcSpawnerFromFile.Position.Y, npcSpawnerFromFile.Position.Z))
                    {
                        Logger.Trace(
                            "Skipping json fallback duplicate (UnitId: {0}, Position: {1})",
                            npcSpawnerFromFile.UnitId, npcSpawnerFromFile.Position);
                        continue;
                    }
                    if (!NpcManager.Instance.Exist(npcSpawnerFromFile.UnitId))
                    {
                        Logger.Trace($"Npc Template {npcSpawnerFromFile.UnitId} (file entry {entry}) doesn't exist - {jsonFileName}");
                        continue;
                    }
                    npcSpawnerFromFile.Position.WorldId = World.Id;
                    npcSpawnerFromFile.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, npcSpawnerFromFile.Position.X, npcSpawnerFromFile.Position.Y);
                    npcSpawnerFromFile.Position.Yaw = npcSpawnerFromFile.Position.Yaw.DegToRad();
                    npcSpawnerFromFile.Position.Pitch = npcSpawnerFromFile.Position.Pitch.DegToRad();
                    npcSpawnerFromFile.Position.Roll = npcSpawnerFromFile.Position.Roll.DegToRad();
                    AddNpcSpawner(npcSpawnerFromFile, isPlacement: true);
                }
            }
            else
            {
                throw new GameException($"SpawnManager: Parse {jsonFileName} file");
            }
        }
        return true;
    }

    /// <summary>
    /// One of the NPCs a spawner of the game data lists, by their weights
    /// </summary>
    /// <param name="template">The spawner</param>
    /// <param name="otherwise">The NPC for a spawner that is missing or lists none</param>
    internal static uint PickNpc(NpcSpawnerTemplate template, uint otherwise)
    {
        var npcs = template?.Npcs?.Where(npc => npc is { MemberType: "Npc", Weight: > 0f }).ToList();
        return npcs is { Count: > 0 } ? npcs.RandomElementByWeight(npc => npc.Weight)?.MemberId ?? otherwise : otherwise;
    }

    private static string[] ReverseSpawnFiles(string[] spawnFiles)
    {
        if (spawnFiles is not { Length: not 0 })
        {
            return [];
        }

        var reversedFiles = new string[spawnFiles.Length];

        for (var i = 0; i < spawnFiles.Length; i++)
        {
            reversedFiles[i] = spawnFiles[spawnFiles.Length - 1 - i];
        }

        return reversedFiles;
    }

    private bool LoadDoodadSpawns(string worldPath)
    {
        DoodadSpawners.Clear();
        string[] doodadFiles;
        try
        {
            doodadFiles = Directory.GetFiles(worldPath, "doodad_spawns*.json");
        }
        catch (Exception)
        {
            return false;
        }
        doodadFiles = ReverseSpawnFiles(doodadFiles);
        foreach (var jsonFileName in doodadFiles)
        {
            if (!File.Exists(jsonFileName))
            {
                Logger.Info($"World {World} is missing {Path.GetFileName(jsonFileName)}");
                continue;
            }
            var contents = FileManager.GetFileContents(jsonFileName);
            if (string.IsNullOrWhiteSpace(contents))
            {
                Logger.Warn($"File {jsonFileName} is empty.");
                continue;
            }
            if (JsonHelper.TryDeserializeObject(contents, out List<DoodadSpawner> spawners, out _))
            {
                var entry = 0;
                foreach (var spawner in spawners)
                {
                    entry++;
                    spawner.ParentWorld = World;

                    // Check for duplication by UnitId and Position
                    if (DoodadSpawners.Values
                        .Any(existingSpawner => existingSpawner.UnitId == spawner.UnitId &&
                                                Math.Abs(existingSpawner.Position.X - spawner.Position.X) < 0.01f &&
                                                Math.Abs(existingSpawner.Position.Y - spawner.Position.Y) < 0.01f &&
                                                Math.Abs(existingSpawner.Position.Z - spawner.Position.Z) < 0.01f
                                                ))
                    {
                        Logger.Trace($"Duplicate Doodad spawner found in {jsonFileName} (UnitId: {spawner.UnitId}, Position: {spawner.Position})");
                        continue;
                    }
                    if (!DoodadManager.Instance.Exist(spawner.UnitId))
                    {
                        Logger.Trace($"Doodad Template {spawner.UnitId} (file entry {entry}) doesn't exist - {jsonFileName}");
                        continue;
                    }
                    spawner.Id = _nextId;
                    spawner.Position.WorldId = World.Id;
                    spawner.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, spawner.Position.X, spawner.Position.Y);
                    spawner.Position.Yaw = spawner.Position.Yaw.DegToRad();
                    spawner.Position.Pitch = spawner.Position.Pitch.DegToRad();
                    spawner.Position.Roll = spawner.Position.Roll.DegToRad();
                    if (DoodadSpawners.TryAdd(_nextId, spawner))
                    {
                        _nextId++;
                    }
                }
            }
            else
            {
                throw new GameException($"SpawnManager: Parse {jsonFileName} file");
            }
        }

        return true;
    }

    private bool LoadTransferSpawns(string worldPath)
    {
        TransferSpawners.Clear();
        string[] transferFiles;
        try
        {
            transferFiles = Directory.GetFiles(worldPath, "transfer_spawns*.json");
        }
        catch (Exception)
        {
            return false;
        }
        foreach (var jsonFileName in transferFiles)
        {
            if (!File.Exists(jsonFileName))
            {
                Logger.Info($"World {World} is missing {Path.GetFileName(jsonFileName)}");
                continue;
            }

            var contents = FileManager.GetFileContents(jsonFileName);

            if (string.IsNullOrWhiteSpace(contents))
            {
                Logger.Warn($"File {jsonFileName} doesn't exists or is empty.");
                continue;
            }

            if (JsonHelper.TryDeserializeObject(contents, out List<TransferSpawner> spawners, out _))
            {
                var entry = 0;
                foreach (var spawner in spawners)
                {
                    entry++;
                    spawner.ParentWorld = World;
                    
                    if (!TransferGameData.Instance.Exist(spawner.UnitId))
                    {
                        Logger.Warn($"Transfer Template {spawner.UnitId} (file entry {entry}) doesn't exist - {jsonFileName}");
                        continue;
                    }

                    spawner.Id = _nextId;
                    spawner.Position.WorldId = World.Id;
                    spawner.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, spawner.Position.X, spawner.Position.Y);
                    spawner.Position.Yaw = spawner.Position.Yaw.DegToRad();
                    spawner.Position.Pitch = spawner.Position.Pitch.DegToRad();
                    spawner.Position.Roll = spawner.Position.Roll.DegToRad();
                    if (TransferSpawners.TryAdd(_nextId, spawner))
                    {
                        _nextId++;
                    }
                }
            }
            else
            {
                throw new GameException($"SpawnManager: Parse {jsonFileName} file");
            }
        }
        return true;
    }

    private bool LoadGimmickSpawns(string worldPath)
    {
        GimmickSpawners.Clear();
        string[] gimmickFiles;
        try
        {
            gimmickFiles = Directory.GetFiles(worldPath, "gimmick_spawns*.json");
        }
        catch (Exception)
        {
            return false;
        }
        foreach (var jsonFileName in gimmickFiles)
        {
            if (!File.Exists(jsonFileName))
            {
                Logger.Info($"World {World} is missing {Path.GetFileName(jsonFileName)}");
                continue;
            }

            var contents = FileManager.GetFileContents(jsonFileName);

            if (string.IsNullOrWhiteSpace(contents))
            {
                Logger.Warn($"File {jsonFileName} doesn't exists or is empty.");
                continue;
            }

            if (JsonHelper.TryDeserializeObject(contents, out List<GimmickSpawner> spawners, out var gimmickException))
            {
                var entry = 0;
                foreach (var spawner in spawners)
                {
                    entry++;
                    spawner.ParentWorld = World;
                    if (spawner.UnitId != 0 && !GimmickGameData.Instance.Exist(spawner.UnitId))
                    {
                        Logger.Error($"Gimmick Template {spawner.UnitId} (file entry {entry}) doesn't exist - {jsonFileName}");
                        continue;
                    }

                    spawner.Id = _nextId;
                    spawner.Position.WorldId = World.Id;
                    spawner.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, spawner.Position.X, spawner.Position.Y);
                    if (GimmickSpawners.TryAdd(_nextId, spawner))
                    {
                        _nextId++;
                    }
                }
            }
            else
            {
                throw gimmickException;// new GameException($"SpawnManager: Parse {jsonFileName} file");
            }
        }
        return true;
    }

    private bool LoadSlaveSpawns(string worldPath)
    {
        SlaveSpawners.Clear();
        string[] slaveFiles;
        try
        {
            slaveFiles = Directory.GetFiles(worldPath, "slave_spawns*.json");
        }
        catch (Exception)
        {
            return false;
        }
        foreach (var jsonFileName in slaveFiles)
        {
            if (!File.Exists(jsonFileName))
            {
                Logger.Info($"World {World} is missing {Path.GetFileName(jsonFileName)}");
                continue;
            }

            var contents = FileManager.GetFileContents(jsonFileName);

            if (string.IsNullOrWhiteSpace(contents))
            {
                Logger.Warn($"File {jsonFileName} doesn't exists or is empty.");
                continue;
            }

            if (JsonHelper.TryDeserializeObject(contents, out List<SlaveSpawner> spawners, out _))
            {
                var entry = 0;
                foreach (var spawner in spawners)
                {
                    entry++;
                    if (!SlaveGameData.Instance.Exist(spawner.UnitId))
                    {
                        Logger.Warn($"Slave Template {spawner.UnitId} (file entry {entry}) doesn't exist - {jsonFileName}");
                        continue;
                    }

                    spawner.Id = _nextId;
                    spawner.World = World;
                    spawner.Position.WorldId = World.Id;
                    spawner.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, spawner.Position.X, spawner.Position.Y);
                    spawner.Position.Yaw = spawner.Position.Yaw.DegToRad();
                    spawner.Position.Pitch = spawner.Position.Pitch.DegToRad();
                    spawner.Position.Roll = spawner.Position.Roll.DegToRad();
                    if (SlaveSpawners.TryAdd(_nextId, spawner))
                    {
                        _nextId++;
                    }
                }
            }
            else
            {
                throw new GameException($"SpawnManager: Parse {jsonFileName} file");
            }
        }
        return true;
    }

    public List<Doodad> GetPlayerDoodads(uint charId)
    {
        lock (_playerDoodadsLock)
            return PlayerDoodads.Where(d => d.OwnerId == charId).ToList();
    }

    public List<Doodad> GetAllPlayerDoodads()
    {
        lock (_playerDoodadsLock)
            return [.. PlayerDoodads];
    }

    public void RemovePlayerDoodad(Doodad doodad)
    {
        lock (_playerDoodadsLock)
            PlayerDoodads.Remove(doodad);
    }

    public void AddPlayerDoodad(Doodad doodad)
    {
        if (doodad == null)
            return;

        lock (_playerDoodadsLock)
            PlayerDoodads.Add(doodad);
    }

    /// <summary>
    /// Load Persistent Doodads from the DataBase
    /// </summary>
    /// <param name="ownerTypeToSpawn">Only spawn doodads that have this ownerType</param>
    /// <param name="ownerToSpawnId">Only spawn doodads with a specific ownerId, -1 for all doodads of the given ownerType</param>
    /// <param name="useParentObject">If not null, force-set the Parent object of the loaded data</param>
    /// <param name="doSpawn">If true, also sends a Spawn() command after loading the doodad</param>
    /// <returns></returns>
    public int SpawnPersistentDoodads(DoodadOwnerType ownerTypeToSpawn, int ownerToSpawnId = -1, GameObject useParentObject = null, bool doSpawn = false)
    {
        var spawnCount = 0;
        var newCoffers = new List<Doodad>();
        using var connection = MySQL.CreateConnection();
        using (var command = connection.CreateCommand())
        {
            // Sorting required to make sure parenting doesn't produce invalid parents (normally)

            command.CommandText = "SELECT * FROM doodads WHERE owner_type = @OwnerType";
            if (ownerToSpawnId >= 0)
                command.CommandText += " AND house_id = @OwnerId";
            command.CommandText += " ORDER BY `plant_time`";
            command.Parameters.AddWithValue("OwnerType", (byte)ownerTypeToSpawn);
            if (ownerToSpawnId >= 0)
                command.Parameters.AddWithValue("OwnerId", ownerToSpawnId);
            command.Prepare();
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    var templateId = reader.GetUInt32("template_id");
                    var dbId = reader.GetUInt32("id");
                    var phaseId = reader.GetUInt32("current_phase_id");
                    var x = reader.GetFloat("x");
                    var y = reader.GetFloat("y");
                    var z = reader.GetFloat("z");
                    var roll = reader.GetFloat("roll");
                    var pitch = reader.GetFloat("pitch");
                    var yaw = reader.GetFloat("yaw");
                    var scale = reader.GetFloat("scale");
                    var plantTime = reader.GetDateTime("plant_time");
                    var growthTime = reader.GetDateTime("growth_time");
                    var phaseTime = reader.GetDateTime("phase_time");
                    var ownerId = reader.GetUInt32("owner_id");
                    var ownerType = (DoodadOwnerType)reader.GetByte("owner_type");
                    var attachPoint = (AttachPointKind)reader.GetUInt32("attach_point");
                    var itemId = reader.GetUInt64("item_id");
                    var houseId = reader.GetUInt32("house_id"); // actually DbId of the parent/owner (house, slave, etc.)
                    var parentDoodad = reader.GetUInt32("parent_doodad");
                    var itemTemplateId = reader.GetUInt32("item_template_id");
                    var itemContainerId = reader.GetUInt64("item_container_id");
                    var data = reader.GetInt32("data");
                    var farmType = (FarmType)reader.GetUInt32("farm_type");

                    var doodad = DoodadManager.Instance.Create(World, 0, templateId, null, true);

                    //doodad.Spawner = new DoodadSpawner();
                    //doodad.Spawner.UnitId = templateId;
                    doodad.IsPersistent = true;
                    doodad.DbId = dbId;
                    doodad.FuncGroupId = phaseId;
                    doodad.OwnerId = ownerId;
                    doodad.OwnerType = ownerType;
                    doodad.AttachPoint = attachPoint;
                    doodad.PlantTime = plantTime;
                    doodad.GrowthTime = growthTime;
                    doodad.OverridePhaseTime = phaseTime;
                    doodad.PhaseTime = phaseTime;
                    doodad.ItemId = itemId;
                    doodad.OwnerDbId = houseId;
                    doodad.SetScale(scale != 0f ? scale : 1f);
                    // Try to grab info from the actual item if it still exists
                    var sourceItem = ItemManager.Instance.GetItemByItemId(itemId);
                    doodad.ItemTemplateId = sourceItem?.TemplateId ?? itemTemplateId;
                    // Grab Ucc from its old source item
                    doodad.UccId = sourceItem?.UccId ?? 0;
                    doodad.SetData(data); // Directly assigning to Data property would trigger a .Save()
                    doodad.FarmType = farmType;

                    // Apparently this is only a reference value, so might not actually need to parent it
                    if (parentDoodad > 0)
                    {
                        // var pDoodad = WorldManager.Instance.GetDoodadByDbId(parentDoodad);
                        var pDoodad = GetAllPlayerDoodads().FirstOrDefault(d => d.DbId == parentDoodad);
                        if (pDoodad == null)
                        {
                            Logger.Warn($"Unable to place doodad {dbId} can't find it's parent doodad {parentDoodad}");
                        }
                        else
                        {
                            doodad.Transform.Parent = pDoodad.Transform;
                            doodad.ParentObj = pDoodad;
                            doodad.ParentObjId = pDoodad.ObjId;
                        }
                    }

                    // For the doodads of a vehicle the column holds the id of the vehicle
                    if (houseId > 0 && doodad.ParentObjId <= 0 && useParentObject == null)
                    {
                        var owningHouse = HousingManager.Instance.GetHouseById(doodad.OwnerDbId);
                        if (owningHouse == null)
                        {
                            Logger.Warn($"Unable to place doodad {dbId} can't find it's owning house {houseId}");
                        }
                        else
                        {
                            doodad.Transform.Parent = owningHouse.Transform;
                            doodad.ParentObj = owningHouse;
                            doodad.ParentObjId = owningHouse.ObjId;

                            // If persistent house doodads are enabled and this doodad matches a binding
                            // from the house template, register it in AttachedDoodads so
                            // House.Spawn/Show/Hide/Delete handle it correctly.
                            if (AppConfiguration.Instance.World.UsePersistentHouseDoodads)
                            {
                                var isBoundDoodad = owningHouse.Template?.HousingBindingDoodad != null &&
                                    owningHouse.Template.HousingBindingDoodad.Any(b =>
                                        b.DoodadId == templateId && b.AttachPointId == attachPoint);
                                if (isBoundDoodad)
                                    owningHouse.AttachedDoodads.Add(doodad);
                            }
                        }
                    }

                    if (useParentObject != null)
                    {
                        doodad.ParentObj = useParentObject;
                        doodad.ParentObjId = useParentObject.ObjId;
                        doodad.Transform.Parent = useParentObject.Transform;
                    }

                    doodad.Transform.Local.SetPosition(x, y, z);
                    doodad.Transform.Local.SetRotation(roll, pitch, yaw);
                    if (doodad.ParentObj is House boundHouse &&
                        TerritoryMemoryEmber.FindAttachment(boundHouse.Template, templateId, attachPoint)?.Position is { } position)
                    {
                        doodad.Transform.Local.ApplyWorldSpawnPositionWithDeg(position);
                        var worldPosition = doodad.Transform.World.Position;
                        doodad.Transform.ZoneId = WorldManager.Instance.GetZoneId(World.Template, worldPosition.X, worldPosition.Y);
                        if (boundHouse.TemplateId == TerritoryMemoryEmber.Marketplace)
                            doodad.FuncGroupId = doodad.GetFuncGroupId();
                    }

                    // Attach ItemContainer to coffer if needed
                    if (doodad is DoodadCoffer coffer)
                    {
                        if (itemContainerId > 0)
                        {
                            var itemContainer = ItemManager.Instance.GetItemContainerByDbId(itemContainerId);
                            if (itemContainer is CofferContainer cofferContainer)
                                coffer.ItemContainer = cofferContainer;
                            else
                                Logger.Error($"Unable to attach ItemContainer {itemContainerId} to DoodadCoffer, objId: {doodad.ObjId}, DbId: {doodad.DbId}");
                        }
                        else
                        {
                            Logger.Warn($"DoodadCoffer has no persistent ItemContainer assigned to it, creating new one, objId: {doodad.ObjId}, DbId: {doodad.DbId}");
                            coffer.InitializeCoffer(ownerId);
                            newCoffers.Add(coffer); // Mark for saving again later when we're done with this loop
                        }
                    }

                    if (ownerTypeToSpawn == DoodadOwnerType.Slave && useParentObject is Slave parentSlave)
                    {
                        parentSlave.AddAttachedDoodad(doodad);
                    }

                    doodad.InitDoodad();

                    AddPlayerDoodad(doodad);
                    spawnCount++;

                    if (doSpawn)
                        doodad.Spawn();
                }
            }
        }
        // Save Coffer Doodads that had a new ItemContainer created for them (should only happen on first run if there were already coffers placed)
        foreach (var coffer in newCoffers)
            coffer.Save();

        return spawnCount;
    }

    internal void SpawnStaticDoodads()
    {
        var spawnStartTime = DateTime.UtcNow;
        Logger.Info($"Spawning {DoodadSpawners.Count} Doodads in world {World}");
        var count = 0;
        foreach (var spawner in DoodadSpawners.Values)
        {
            spawner.Spawn(0);
            count++;
            if (count % 5000 == 0)
                Logger.Debug($"In world {World} Doodads spawned: {count}...");
        }

        Logger.Info($"In world {World} Doodads spawned: {count} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
    }

    public void SpawnAll()
    {
        Logger.Info("Spawning NPCs...");
        //Task.Run(SpawnAllNpcs);

        Logger.Info("Spawning Doodads...");
        SpawnTasks.Add(Task.Run(() =>
        {
            SpawnStaticDoodads();

            // you have to wait for all the doodads to spawn before trying to initialize the fish schools
            FishSchoolManager.Instance.Load(World);

            // The courtrooms need their seats and judges, which only the main world has
            if (World.Id == WorldManager.DefaultInstanceId)
            {
                TrialManager.Instance.Load();
                TrialManager.Instance.InitializeDoodads(World);
                TrialManager.Instance.InitializeNpc(World);
            }
        }));

        Logger.Info("Spawning Transfers...");
        SpawnTasks.Add(Task.Run(() =>
        {
            var spawnStartTime = DateTime.UtcNow;
            Logger.Info($"Spawning {TransferSpawners.Count} Transfers in world {World}");
            var count = 0;
            foreach (var spawner in TransferSpawners.Values)
            {
                spawner.SpawnAll();
                count++;
                if (count % 25 == 0)
                {
                    Logger.Debug($"In world {World} Transfers spawned: {count}...");
                }
            }

            Logger.Info($"In world {World} Transfers spawned: {count} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
        }));

        Logger.Info("Spawning Gimmicks...");
        SpawnTasks.Add(Task.Run(() =>
        {
            var spawnStartTime = DateTime.UtcNow;
            Logger.Info($"Spawning {GimmickSpawners.Count} Gimmicks in world {World}");
            var count = 0;
            foreach (var spawner in GimmickSpawners.Values)
            {
                spawner.Spawn(0);
                count++;
                if (count % 25 == 0)
                {
                    Logger.Debug($"In world {World} Gimmicks spawned: {count}...");
                }
            }

            Logger.Info($"In world {World} Gimmicks spawned: {count} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
        }));

        Logger.Info("Spawning Slaves...");
        SpawnTasks.Add(Task.Run(() =>
        {
            var spawnStartTime = DateTime.UtcNow;
            Logger.Info($"Spawning {SlaveSpawners.Count} Slaves in world {World}");
            var count = 0;
            foreach (var spawner in SlaveSpawners.Values)
            {
                spawner.World = World;
                spawner.Spawn(0);
                count++;
                if (count % 25 == 0)
                {
                    Logger.Debug($"In world {World} Slaves spawned: {count}...");
                }
            }

            Logger.Info($"In world {World} slaves spawned: {count} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
        }));

        Logger.Info("Spawning Player Doodads asynchronously...");
        SpawnTasks.Add(Task.Run(() =>
        {
            var spawnStartTime = DateTime.UtcNow;
            if (PlayerDoodads.Count > 0)
                Logger.Info($"Spawning {PlayerDoodads.Count} Player Doodads");
            var count = 0;
            foreach (var doodad in GetAllPlayerDoodads())
            {
                if (doodad.Spawner == null)
                {
                    doodad.Spawn();
                    count++;
                    if (count % 25 == 0)
                    {
                        Logger.Debug($"In world {World} player doodads spawned: {count}...");
                    }
                }
                else
                {
                    if (doodad.Spawner?.Spawn(doodad.ObjId) == null)
                        Logger.Error($"Failed to spawn player doodad DbId:{doodad.DbId}, TemplateId: {doodad.TemplateId}");
                }
            }
            Logger.Info($"In world {World} player doodads spawned: {count} in {DateTime.UtcNow.Subtract(spawnStartTime)} ({GameService.TimeSinceStart} since server start)");
        }));
    }

    public void Stop()
    {
        lock (_lock)
        {
            _work = false;
        }
    }

    public void AddRespawn(GameObject obj)
    {
        lock (Respawns)
        {
            Respawns.Add(obj);
        }
    }

    internal void RemoveRespawn(GameObject obj)
    {
        lock (Respawns)
        {
            Respawns.Remove(obj);
        }
    }

    public void AddDespawn(GameObject obj)
    {
        lock (Despawns)
        {
            Despawns.Add(obj);
        }
    }

    internal bool TryQueueEffectDespawn(Npc npc, bool scheduleRespawn)
    {
        // Corpse-free kills can be followed by other effects from the same timeout.
        var despawnAt = DateTime.UtcNow.AddMilliseconds(scheduleRespawn ? 100 : 0);
        lock (Despawns)
        {
            if (!ReferenceEquals(npc.ParentWorld, World) || !ReferenceEquals(World.GetNpc(npc.ObjId), npc) ||
                !_effectDespawns.Add(npc))
                return false;
        }

        if (scheduleRespawn && npc.Spawner is { } spawner)
            spawner.DoDespawn(npc, despawnAt);

        lock (Despawns)
        {
            if (_effectDespawns.Contains(npc) && ReferenceEquals(World.GetNpc(npc.ObjId), npc))
            {
                npc.Despawn = despawnAt;
                Despawns.Add(npc);
            }
        }
        return true;
    }

    private bool IsEffectDespawn(Npc npc)
    {
        lock (Despawns)
            return _effectDespawns.Contains(npc);
    }

    private void RemoveDespawn(GameObject obj)
    {
        lock (Despawns)
        {
            Despawns.Remove(obj);
            if (obj is Npc npc)
                _effectDespawns.Remove(npc);
        }
    }

    private HashSet<GameObject> GetRespawnsReady()
    {
        HashSet<GameObject> temp;
        lock (Respawns)
        {
            temp = [.. Respawns];
        }

        var res = new HashSet<GameObject>();
        foreach (var npc in temp.Where(npc => npc.Respawn <= DateTime.UtcNow))
            res.Add(npc);

        return res;
    }

    private HashSet<GameObject> GetDespawnsReady()
    {
        HashSet<GameObject> temp;
        lock (Despawns)
        {
            temp = [.. Despawns];
        }

        var res = new HashSet<GameObject>();
        foreach (var item in temp.Where(item => item.Despawn <= DateTime.UtcNow))
            res.Add(item);

        return res;
    }

    /// <summary>An object that could not be handled is tried again after this time</summary>
    private static readonly TimeSpan s_retryAfterError = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Handles timed re-spawning and de-spawning tick
    /// </summary>
    private void CheckRespawns()
    {
        while (_work)
        {
            // An error that leaves this thread would end the whole server
            try
            {
                CheckRespawnsOnce();
            }
            catch (Exception e)
            {
                Logger.Error(e, $"Respawn check failed in world {World}");
            }

            Thread.Sleep(1000);
        }
    }

    private void CheckRespawnsOnce()
    {
        var respawns = GetRespawnsReady();
        if (respawns.Count > 0)
        {
            foreach (var obj in respawns)
            {
                try
                {
                    if (obj.Respawn >= DateTime.UtcNow)
                        continue;
                    if (obj is Npc { Spawner: not null } npc)
                    {
                        var spawner = npc.Spawner;
                        var world = npc.ParentWorld;
                        if (ZoneNpcSpawnRules.AuthoritativeFromClientG
                            && spawner.ZonePopulationManaged
                            && world.ZoneNpcSpawn?.OwnsPlacement(spawner.SpawnerId) == true)
                        {
                            spawner.SetSpawnScheduled(false);
                            world.ZoneNpcSpawn.EnqueueRespawn(spawner);
                        }
                        else
                        {
                            // Tried too early the spawner blocks itself for good, so this one waits for its place
                            if (spawner.IsPlaceTaken(npc))
                                continue;

                            //npc.Spawner.Respawn(npc);
                            spawner.SetSpawnScheduled(false); // in the Update() method, enable spawn
                        }
                    }

                    if (obj is Doodad doodad)
                        doodad.Spawner.Respawn(doodad);
                    if (obj is Transfer transfer)
                        transfer.Spawner.Respawn(transfer);
                    if (obj is Gimmick gimmick)
                        gimmick.Spawner.Respawn(gimmick);
                    RemoveRespawn(obj);
                }
                catch (Exception e)
                {
                    // One object that fails must not keep the others waiting
                    obj.Respawn = DateTime.UtcNow + s_retryAfterError;
                    Logger.Error(e, $"Respawn failed for {obj.DebugName()}");
                }
            }
        }

        var deSpawns = GetDespawnsReady();
        if (deSpawns.Count > 0)
        {
            foreach (var obj in deSpawns)
            {
                try
                {
                    if (obj.Despawn >= DateTime.UtcNow)
                        continue;
                    if (obj is Npc effectNpc && IsEffectDespawn(effectNpc))
                    {
                        if (!ReferenceEquals(World.GetNpc(effectNpc.ObjId), effectNpc))
                        {
                            RemoveDespawn(effectNpc);
                            continue;
                        }

                        effectNpc.Buffs.CancelAllEffectTasks();
                        if (effectNpc.Spawner == null)
                            effectNpc.UnregisterNpcEvents();
                    }
                    if (obj is Npc { Spawner: not null } npc)
                        npc.Spawner.Despawn(npc);
                    else if (obj is Doodad { Spawner: not null } doodadWithSpawner)
                        doodadWithSpawner.Spawner.Despawn(doodadWithSpawner);
                    else if (obj is Transfer { Spawner: not null } transfer)
                        transfer.Spawner.Despawn(transfer);
                    else if (obj is Gimmick { Spawner: not null } gimmick)
                        gimmick.Spawner.Despawn(gimmick);
                    else if (obj is Slave slave) // slaves don't have a spawner, but this is used for delayed despawn of un-summoned boats
                        slave.Delete();
                    else if (obj is Doodad doodadWithNoSpawner)
                        doodadWithNoSpawner.Delete();
                    else
                        obj.Delete();

                    obj.ReleaseObjId();
                    RemoveDespawn(obj);
                }
                catch (Exception e)
                {
                    obj.Despawn = DateTime.UtcNow + s_retryAfterError;
                    Logger.Error(e, $"Despawn failed for {obj.DebugName()}");
                }
            }
        }

        // Check if any Npcs with loot need to be made public
        var makePublic = World.GetNpcsToMakePublicLooting();
        if (makePublic.Count > 0)
        {
            foreach (var npc in makePublic)
            {
                try
                {
                    npc.LootingContainer.MakeLootPublic();
                }
                catch (Exception e)
                {
                    Logger.Error(e, $"Loot of {npc.DebugName()} could not be made public");
                }
            }
        }
    }
    
    /// <summary>
    /// Gets all Spawners.
    /// </summary>
    public Dictionary<uint, List<NpcSpawner>> GetAllSpawners()
    {
        Dictionary<uint, List<NpcSpawner>> temp;
        lock (NpcSpawners)
        {
            temp = NpcSpawners.ToDictionary(
                entry => entry.Key,
                entry => entry.Value.ToList()
            );
        }

        return temp;
    }

    /// <summary>
    /// The spawners that players in these squares may have woken up, see <see cref="NpcSpawnerMap"/>.
    /// This is asked every second, a copy of all spawners as above would be made each time otherwise.
    /// </summary>
    public IReadOnlyCollection<NpcSpawner> GetSpawnersNear(IReadOnlyCollection<(int X, int Y)> playerCells)
    {
        return GetSpawnerMap().Near(playerCells);
    }

    /// <summary>
    /// Has to be called after spawners got another place, players near the new place would not wake them up otherwise
    /// </summary>
    public void OnNpcSpawnersMoved()
    {
        lock (NpcSpawners)
            _npcSpawnerMap = null;
    }

    private NpcSpawnerMap GetSpawnerMap()
    {
        lock (NpcSpawners)
        {
            return _npcSpawnerMap ??= new NpcSpawnerMap(NpcSpawners.Values.SelectMany(spawners => spawners));
        }
    }

    /// <summary>
    /// Takes monsters out of the world in places where nobody has been for a while
    /// </summary>
    /// <param name="emptySince">Places that had a player near after this time are left alone</param>
    /// <param name="most">The rest waits for the next call once this many have left</param>
    /// <returns>How many left the world</returns>
    public int UnloadEmptyPlaces(DateTime emptySince, int most)
    {
        var unloaded = 0;
        foreach (var spawner in GetSpawnerMap().All)
        {
            unloaded += spawner.Unload(emptySince);
            if (unloaded >= most)
                break;
        }

        return unloaded;
    }

    public List<NpcSpawner> GetNpcSpawner(uint spawnerId)
    {
        var matches = FindNpcEventSpawners(spawnerId);
        foreach (var spawner in matches)
        {
            spawner.Template.Npcs[^1].MemberId = spawner.UnitId;
            spawner.Template.Npcs[^1].UnitId = spawner.UnitId;
            spawner.Template.Npcs[^1].MemberType = "Npc";
        }
        return matches;
    }

    internal void DespawnNpcEventSpawners(uint spawnerId)
    {
        foreach (var spawner in FindNpcEventSpawners(spawnerId))
        {
            if (ReferenceEquals(spawner.ParentWorld, World))
                spawner.QueueEffectDespawns(this);
        }
    }

    /// <summary>
    /// Whether a summon with this spawner has a place in this world
    /// </summary>
    internal bool HasNpcEventSpawner(uint spawnerId) => FindNpcEventSpawners(spawnerId).Count > 0;

    /// <summary>
    /// Whether the NPCs of this spawner only appear when something calls them
    /// </summary>
    internal bool IsNpcEventSpawner(NpcSpawner spawner) =>
        spawner != null && FindNpcEventSpawners(spawner.Id).Contains(spawner);

    /// <summary>
    /// Brings a killed NPC back before its time, unless another one of its kind is alive nearby
    /// </summary>
    internal bool CallBackNpc(uint npcId, Vector3 position, float range)
    {
        List<NpcSpawner> places;
        lock (NpcSpawners)
        {
            places = NpcSpawners.Values.SelectMany(spawners => spawners)
                .Where(spawner => spawner.UnitId == npcId && spawner.Position != null &&
                                  Vector3.Distance(spawner.Position.AsPositionVector(), position) <= range)
                .OrderBy(spawner => Vector3.DistanceSquared(spawner.Position.AsPositionVector(), position))
                .ToList();
        }

        return !places.Exists(spawner => spawner.HasLivingNpc()) && places.Exists(spawner => spawner.CallBack());
    }

    private List<NpcSpawner> FindNpcEventSpawners(uint spawnerId)
    {
        var matches = new List<NpcSpawner>();
        lock (NpcSpawners)
        {
            foreach (var spawners in NpcEventSpawners.Values)
            {
                if (spawners == null)
                    continue;
                foreach (var spawner in spawners)
                {
                    if (spawner.Id == spawnerId)
                        matches.Add(spawner);
                }
            }
        }
        return matches;
    }
    
    /// <summary>
    /// Creates a new Npc spawner at unit location
    /// </summary>
    /// <param name="unitId"></param>
    /// <param name="unit"></param>
    /// <returns></returns>
    public NpcSpawner GetNpcSpawner(uint unitId, BaseUnit unit)
    {
        lock (_lockSpawner)
        {
            var spawner = new NpcSpawner { ParentWorld = World };
            var npcSpawnersIds = NpcGameData.Instance.GetSpawnerIds(unitId);
            if (npcSpawnersIds == null)
            {
                spawner.UnitId = unitId;
                spawner.Id = ObjectIdManager.Instance.GetNextId();
                spawner.NpcSpawnerIds = [spawner.Id];
                spawner.Template = new NpcSpawnerTemplate(spawner.Id);
                spawner.Template.Npcs[0].MemberId = spawner.UnitId;
                spawner.Template.Npcs[0].UnitId = spawner.UnitId;
                spawner.Template.Npcs[0].MemberType = "Npc";
            }
            else
            {
                spawner.UnitId = unitId;
                spawner.Id = npcSpawnersIds[0];
                spawner.NpcSpawnerIds = [spawner.Id];
                spawner.Template = NpcGameData.Instance.GetNpcSpawnerTemplate(spawner.Id);
                if (spawner.Template == null)
                {
                    return null;
                }

                spawner.Template.Npcs = [];
                var nsn = NpcGameData.Instance.GetNpcSpawnerNpc(spawner.Id);
                if (nsn == null)
                {
                    return null;
                }

                spawner.Template.Npcs.Add(nsn);
                spawner.Template.Npcs[0].MemberId = spawner.UnitId;
                spawner.Template.Npcs[0].UnitId = spawner.UnitId;
            }

            spawner.Position = new WorldSpawnPosition
            {
                WorldId = unit.Transform.WorldId,
                ZoneId = unit.Transform.ZoneId,
                X = unit.Transform.World.Position.X,
                Y = unit.Transform.World.Position.Y,
                Z = unit.Transform.World.Position.Z,
                Yaw = unit.Transform.World.Rotation.Z,
                Pitch = 0,
                Roll = 0
            };

            return spawner;
        }
    }

    public bool CloneNpcEventSpawners(byte from, byte to)
    {
        lock (NpcSpawners)
        {
            NpcEventSpawners.TryGetValue(from, out var value);
            return NpcEventSpawners.TryAdd(to, value);
        }
    }

    public bool RemoveNpcEventSpawners(byte from)
    {
        lock (NpcSpawners)
            return NpcEventSpawners.Remove(from, out _);
    }

    /// <summary>
    /// Gets a list of all Treasure Chests in the world that can be dug up
    /// </summary>
    /// <returns></returns>
    public List<DoodadSpawner> GetTreasureChestDoodadSpawners()
    {
        var chestTemplateIds = DoodadManager.Instance.GetTreasureChestTemplateIds();
        if (chestTemplateIds == null)
            return [];
        return DoodadSpawners.Values.Where(ds => chestTemplateIds.Contains(ds.RespawnDoodadTemplateId) || chestTemplateIds.Contains(ds.UnitId)).ToList();
    }

    /// <summary>
    /// Gets the spawners of an npc
    /// </summary>
    public List<NpcSpawner> GetNpcSpawnersOf(uint unitId)
    {
        lock (NpcSpawners)
            return [.. _spawnersOfNpc.GetValueOrDefault(unitId, [])];
    }

    /// <summary>
    /// Adds one doodad spawn point (from the world editor). It doesn't spawn the doodad: at startup SpawnAll does,
    /// later the caller does.
    /// </summary>
    public void AddDoodadSpawner(DoodadSpawner spawner)
    {
        spawner.ParentWorld = World;
        spawner.Position.WorldId = World.Id;
        spawner.Position.ZoneId = WorldManager.Instance.GetZoneId(World.Template, spawner.Position.X, spawner.Position.Y);
        lock (NpcSpawners) // the lock AddNpcSpawner uses for _nextId
        {
            spawner.Id = _nextId++;
            lock (DoodadSpawners)
                DoodadSpawners.TryAdd(spawner.Id, spawner);
        }
    }

    /// <summary>
    /// Snapshot of all doodad spawners (used by the world editor). The dictionary only changes while spawns load
    /// and when the world editor adds one (under this lock), so a copy taken at the wrong moment is simply retried.
    /// </summary>
    public List<DoodadSpawner> GetAllDoodadSpawners()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                lock (DoodadSpawners)
                    return DoodadSpawners.Values.ToList();
            }
            catch (InvalidOperationException)
            {
                Thread.Sleep(20);
            }
        }
        return [];
    }

    public void DeleteAllSpawners()
    {
        // First remove all owned spawns and disable the spawner
        // Npc
        foreach (var npcSpawners in NpcSpawners.Values.SelectMany(x => x).ToList())
        {
            foreach (var npc in npcSpawners.SpawnedNpcs.Values.SelectMany(n => n).ToList())
            {
                npc.UnregisterNpcEvents();
                npcSpawners.Despawn(npc);
            }
            npcSpawners.SpawnedNpcs.Clear();
            npcSpawners.ParentWorld = null;
        }

        lock (NpcSpawners)
        {
            NpcSpawners.Clear();
            _spawnersOfNpc.Clear();
            _npcSpawnerMap = null;
        }

        // Doodad
        foreach (var doodadSpawner in DoodadSpawners.Values.ToList())
        {
            foreach (var doodad in doodadSpawner._spawned.ToList())
            {
                doodadSpawner.Despawn(doodad);
            }
            doodadSpawner._spawned.Clear();
            doodadSpawner.ParentWorld = null;
        }
        DoodadSpawners.Clear();
        
        // Gimmick
        GimmickSpawners.Clear();
        foreach (var (_ , gimmick) in World.GimmickManager._activeGimmicks.ToList())
        {
            gimmick.Delete();
        }
    }
}
