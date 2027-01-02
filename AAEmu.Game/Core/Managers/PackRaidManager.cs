using System.Collections.Concurrent;
using System.Numerics;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.AI.v2.Behaviors;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Slaves;
using AAEmu.Game.Models.Game.Trading;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;
using NLog;

namespace AAEmu.Game.Core.Managers;

/// <summary>
/// Has raiders ambush players who carry trade packs, bandits on land and ghost ships at sea. How far somebody came with a
/// pack decides when, so it does not matter how the pack travels. Whether they come at all is decided once for a trip.
/// A pack the raiders get hold of is gone for good.
/// Nobody is ambushed in a zone at peace, and raiders do not follow anybody into one.
/// </summary>
public class PackRaidManager : Singleton<PackRaidManager>, IPackRaidManager
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>People and vehicles this close to each other travel together, in meters</summary>
    private const float CompanyRange = 40f;

    /// <summary>Raiders lie in wait this far away on land, in meters</summary>
    private const float LandDistance = 32f;

    /// <summary>Ghost ships come up this far away, in meters</summary>
    private const float SeaDistance = 80f;

    /// <summary>How close a ghost ship comes, in meters</summary>
    private const float ShipFightDistance = 35f;

    /// <summary>Raiders lose whoever is farther away than this, in meters</summary>
    private const float HuntRange = 140f;

    /// <summary>Raiders carry off packs this close to them, in meters</summary>
    private const float StealRange = 45f;

    /// <summary>Ghost ships keep their distance, so they carry off packs from farther away, in meters</summary>
    private const float SeaStealRange = 90f;

    /// <summary>Water deeper than this carries a ghost ship, in meters</summary>
    private const float SeaDepth = 12f;

    /// <summary>The origin of the ghost ship model lies this far below the water line, in meters</summary>
    private const float ShipDraught = 9f;

    /// <summary>This many peaceful npcs around make a place a settlement</summary>
    private const int SettlementSize = 5;

    private static readonly TimeSpan s_tick = TimeSpan.FromSeconds(1);

    /// <summary>A trip goes on when the pack is picked up again within this time</summary>
    private static readonly TimeSpan s_tripMemory = TimeSpan.FromMinutes(20);

    /// <summary>Raiders give up when they saw nobody for this long</summary>
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(25);

    private enum Fate
    {
        Undecided,
        /// <summary>Raiders come at the next good place</summary>
        Ambushed,
        /// <summary>Nobody comes before the end of the trip</summary>
        Spared
    }

    /// <summary>How far somebody came with a pack</summary>
    private sealed class Trip
    {
        public Fate Fate;
        /// <summary>The packs the fate was decided for, by <see cref="KeyOf"/></summary>
        public HashSet<ulong> Packs = [];
        public Vector3 Last;
        public DateTime SeenAt;
        public Vector2 Velocity;
        public double Travelled;
        public double DueAt;
    }

    /// <summary>Players, vehicles and packs that travel together</summary>
    private sealed class Haul
    {
        public List<Character> People { get; } = [];
        public List<Slave> Vehicles { get; } = [];
        public HashSet<ulong> PackIds { get; } = [];
        /// <summary>The packs of each traveller by <see cref="KeyOf"/>, those on a vehicle belong to everybody on it</summary>
        public Dictionary<uint, HashSet<ulong>> PacksOf { get; } = [];
        public int Packs => Math.Max(1, PackIds.Count);
        public Character Leader => People[0];
    }

    private sealed class Raid
    {
        public uint Id { get; init; }
        public string LeaderName { get; init; }
        public bool AtSea { get; init; }
        public DateTime StartedAt { get; init; }
        public DateTime LastContactAt { get; set; }
        public HashSet<uint> People { get; } = [];
        public List<Slave> Vehicles { get; } = [];
        public HashSet<ulong> PackIds { get; init; } = [];
        public List<Npc> Raiders { get; } = [];
        public Dictionary<uint, DateTime> LyingSince { get; } = [];
        public int Stolen { get; set; }
    }

    private readonly object _lock = new();
    private readonly Dictionary<uint, Trip> _trips = [];
    private readonly List<Raid> _raids = [];
    /// <summary>Those who beat raiders a while ago</summary>
    private readonly PlayerCooldown _rest = new();
    private uint _nextRaidId = 1;
    private int _started;
    private int _won;
    private int _escaped;
    private int _stolen;
    private bool _wasEnabled;

    private static PackRaidConfig Config => AppConfiguration.Instance.PackRaids;

    public void Initialize()
    {
        TickManager.Instance.OnTick.Subscribe(Tick, s_tick, true);
        Logger.Info(Config.Enabled ? $"[RAID] Trade packs are ambushed after {Config.FirstAfterMin} to {Config.FirstAfterMax} m, {Config.Chance}% of the trips" : "[RAID] Ambushes on trade packs are off");
    }

    public string RaidNow(Character character)
    {
        lock (_lock)
        {
            if (character?.ParentWorld is not { } world || world != WorldManager.Instance.MainWorld)
                return "Raiders only come in the main world";

            var haul = FindHauls(world, true).Find(found => found.People.Contains(character));
            if (haul == null)
            {
                haul = new Haul();
                haul.People.Add(character);
            }

            return Start(world, haul, TripOf(character, DateTime.UtcNow), DateTime.UtcNow, out var reason) ? "Raiders are on their way" : reason;
        }
    }

    public int Clear()
    {
        lock (_lock)
        {
            var count = _raids.Count;
            foreach (var raid in _raids)
                SendAway(raid);
            _raids.Clear();
            return count;
        }
    }

    public List<string> Describe()
    {
        lock (_lock)
        {
            var lines = new List<string>
            {
                $"{(Config.Enabled ? "on" : "off")}, {_started} ambushes, {_won} beaten, {_escaped} escaped from, {_stolen} packs stolen"
            };
            lines.AddRange(_raids.Select(raid => $"{raid.LeaderName}: {raid.Raiders.Count(IsAlive)} of {raid.Raiders.Count} raiders {(raid.AtSea ? "at sea" : "on land")}, {raid.Stolen} packs stolen"));
            lines.AddRange(_trips.Select(trip => $"{WorldManager.Instance.GetCharacterById(trip.Key)?.Name ?? trip.Key.ToString()}: {trip.Value.Travelled:F0} m with a pack, {Describe(trip.Value)}"));
            lines.AddRange(_rest.All(DateTime.UtcNow).Select(rest => $"{WorldManager.Instance.GetCharacterById(rest.CharacterId)?.Name ?? rest.CharacterId.ToString()}: no ambush for another {Math.Ceiling(rest.Left.TotalMinutes):F0} minutes after beating raiders"));
            return lines;
        }
    }

    private static string Describe(Trip trip) => trip.Fate switch
    {
        Fate.Spared => "no ambush on this trip",
        Fate.Ambushed => "ambushed or about to be",
        _ => $"decided at {trip.DueAt:F0} m"
    };

    internal void Tick(TimeSpan delta)
    {
        try
        {
            if (!Config.Enabled)
            {
                if (_wasEnabled)
                    Clear();
                _wasEnabled = false;
                return;
            }

            _wasEnabled = true;
            if (WorldManager.Instance.MainWorld is not { } world)
                return;

            lock (_lock)
                Update(world, DateTime.UtcNow);
        }
        catch (Exception e)
        {
            Logger.Error(e, "[RAID] tick failed");
        }
    }

    private void Update(WorldInstance world, DateTime now)
    {
        var hauls = FindHauls(world, false);
        foreach (var haul in hauls)
        {
            Trip farthest = null;
            foreach (var character in haul.People)
            {
                var trip = Travel(world, character, now);
                BeginTripWithNewPacks(trip, haul.PacksOf[character.Id]);
                if (trip.Fate == Fate.Spared)
                    continue;
                if (farthest == null || trip.Travelled - trip.DueAt > farthest.Travelled - farthest.DueAt)
                    farthest = trip;
            }

            if (farthest == null || farthest.Travelled < farthest.DueAt || _raids.Exists(raid => haul.People.Exists(character => raid.People.Contains(character.Id))))
                continue;

            // One who beat raiders a while ago keeps the whole group safe
            if (haul.People.Exists(character => _rest.IsActive(character.Id, now)))
                continue;

            if (farthest.Fate == Fate.Undecided)
                Decide(haul);
            if (farthest.Fate == Fate.Spared)
                continue;

            // Without a good place the raiders try again a moment later
            Start(world, haul, farthest, now, out _);
        }

        for (var i = _raids.Count - 1; i >= 0; i--)
        {
            if (Continue(world, _raids[i], now))
                continue;

            SendAway(_raids[i]);
            _raids.RemoveAt(i);
        }

        foreach (var id in _trips.Where(trip => now - trip.Value.SeenAt > s_tripMemory).Select(trip => trip.Key).ToList())
            _trips.Remove(id);
    }

    #region Trips

    private Trip TripOf(Character character, DateTime now)
    {
        if (_trips.TryGetValue(character.Id, out var trip))
            return trip;

        trip = new Trip
        {
            Last = character.Transform.World.Position,
            SeenAt = now,
            DueAt = PackRaidRules.Between(Config.FirstAfterMin, Config.FirstAfterMax, Random.Shared.NextDouble())
        };
        _trips[character.Id] = trip;
        return trip;
    }

    /// <summary>Follows somebody with a pack. The way through a zone at peace does not count.</summary>
    private Trip Travel(WorldInstance world, Character character, DateTime now)
    {
        var trip = TripOf(character, now);
        var position = character.Transform.World.Position;
        var seconds = (now - trip.SeenAt).TotalSeconds;
        var step = new Vector2(position.X - trip.Last.X, position.Y - trip.Last.Y);
        var travelled = PackRaidRules.Travelled(step.Length(), seconds);
        if (!IsAtPeace(world, position))
            trip.Travelled += travelled;
        if (seconds > 0)
            trip.Velocity = travelled > 0 ? Vector2.Lerp(trip.Velocity, step / (float)seconds, 0.5f) : trip.Velocity * 0.5f;
        trip.Last = position;
        trip.SeenAt = now;
        return trip;
    }

    /// <summary>Somebody who already knows its fate takes the chance again with the next packs</summary>
    private static void BeginTripWithNewPacks(Trip trip, HashSet<ulong> packs)
    {
        if (trip.Fate == Fate.Undecided || !PackRaidRules.IsNewTrip(trip.Packs, packs))
            return;

        trip.Fate = Fate.Undecided;
        Postpone(trip, Config.FirstAfterMin, Config.FirstAfterMax);
    }

    /// <summary>Those who travel together take the chance together, otherwise a large group would hardly ever be lucky</summary>
    private void Decide(Haul haul)
    {
        var fate = Random.Shared.Next(100) < Config.Chance ? Fate.Ambushed : Fate.Spared;
        foreach (var character in haul.People)
        {
            if (!_trips.TryGetValue(character.Id, out var trip) || trip.Fate != Fate.Undecided)
                continue;

            trip.Fate = fate;
            trip.Packs = [.. haul.PacksOf[character.Id]];
        }

        Logger.Info($"[RAID] {haul.Leader.Name} with {haul.People.Count} players and {haul.Packs} packs {(fate == Fate.Ambushed ? "will be ambushed" : "is left alone on this trip")}");
    }

    private static void Postpone(Trip trip, int from, int to)
    {
        trip.DueAt = trip.Travelled + PackRaidRules.Between(from, to, Random.Shared.NextDouble());
    }

    private static ulong KeyOf(Item item)
    {
        return item == null ? 0 : PackRaidRules.PackKey(item.Id, item.CreateTime);
    }

    private static bool IsPack(Item item)
    {
        return item?.Template is BackpackTemplate { BackpackType: BackpackType.TradePack };
    }

    private static bool WearsPack(Character character)
    {
        return IsPack(WornBack(character));
    }

    private static Item WornBack(Character character)
    {
        return character.Inventory?.Equipment?.GetItemBySlot((int)EquipmentItemSlot.Backpack);
    }

    /// <summary>The trade packs on a vehicle and on what is attached to it</summary>
    private static IEnumerable<ulong> Cargo(Slave vehicle)
    {
        return vehicle.AttachedDoodads.ToArray()
            .Where(doodad => doodad.ItemId > 0 && IsPack(ItemManager.Instance.GetItemByItemId(doodad.ItemId)))
            .Select(doodad => doodad.ItemId)
            .Concat(vehicle.AttachedSlaves.ToArray().SelectMany(Cargo));
    }

    private static bool IsRaidable(Character character)
    {
        return character is { IsOnline: true, IsDead: false, Region: not null } && (Config.Bots || !BotManager.IsBot(character));
    }

    /// <summary>
    /// Everybody who is out with trade packs, those who travel together as one
    /// </summary>
    /// <param name="everybody">Also those without a pack, for the command</param>
    private static List<Haul> FindHauls(WorldInstance world, bool everybody)
    {
        var hauls = new List<Haul>();
        var people = world.GetAllCharacters().Where(IsRaidable).ToList();
        if (people.Count == 0)
            return hauls;

        foreach (var vehicle in world.GetAllSlaves())
        {
            if (vehicle.Region == null || vehicle.IsDead || vehicle.ParentObj is Slave)
                continue;

            var place = vehicle.Transform.World.Position;
            var riders = vehicle.AttachedCharacters.Values.Where(people.Contains).ToList();
            var crew = people.Where(character => riders.Contains(character) || character == vehicle.Summoner && Near(character, place)).ToList();
            if (crew.Count == 0)
                continue;

            var packs = Cargo(vehicle).ToList();
            if (packs.Count == 0 && !everybody && !crew.Exists(WearsPack))
                continue;

            var haul = new Haul();
            haul.PackIds.UnionWith(packs);
            haul.Vehicles.Add(vehicle);
            haul.People.AddRange(crew);
            var carried = packs.Select(id => KeyOf(ItemManager.Instance.GetItemByItemId(id))).Concat(crew.Where(WearsPack).Select(character => KeyOf(WornBack(character)))).ToHashSet();
            foreach (var character in crew)
                haul.PacksOf[character.Id] = carried;
            hauls.Add(haul);
        }

        foreach (var character in people)
        {
            if (hauls.Exists(haul => haul.People.Contains(character)) || !everybody && !WearsPack(character))
                continue;

            var haul = new Haul();
            haul.People.Add(character);
            haul.PacksOf[character.Id] = WearsPack(character) ? [KeyOf(WornBack(character))] : [];
            hauls.Add(haul);
        }

        // Travellers who are next to each other are one target
        for (var i = 0; i < hauls.Count; i++)
        {
            for (var j = hauls.Count - 1; j > i; j--)
            {
                if (!Near(hauls[j].Leader, hauls[i].Leader.Transform.World.Position))
                    continue;

                hauls[i].People.AddRange(hauls[j].People.Except(hauls[i].People));
                hauls[i].Vehicles.AddRange(hauls[j].Vehicles.Except(hauls[i].Vehicles));
                hauls[i].PackIds.UnionWith(hauls[j].PackIds);
                foreach (var (id, packs) in hauls[j].PacksOf)
                    hauls[i].PacksOf.TryAdd(id, packs);
                hauls.RemoveAt(j);
            }

            hauls[i].PackIds.UnionWith(hauls[i].People.Where(WearsPack).Select(character => WornBack(character).Id));
        }

        return hauls;
    }

    private static bool Near(Character character, Vector3 place)
    {
        return Vector3.DistanceSquared(character.Transform.World.Position, place) <= CompanyRange * CompanyRange;
    }

    #endregion

    #region Ambush

    private static bool IsAtPeace(WorldInstance world, Vector3 place)
    {
        return ZoneManager.Instance.IsAtPeace(WorldManager.Instance.GetZoneId(world.Template, place.X, place.Y));
    }

    private static bool IsAtPeace(WorldInstance world, Unit unit)
    {
        return IsAtPeace(world, unit.Transform.World.Position);
    }

    private bool Start(WorldInstance world, Haul haul, Trip trip, DateTime now, out string reason)
    {
        var target = haul.Vehicles.FirstOrDefault() ?? (Unit)haul.Leader;
        var from = target.Transform.World.Position;
        reason = "There is no good place for an ambush here";

        if (haul.People.Exists(character => IsAtPeace(world, character)) || haul.Vehicles.Exists(vehicle => IsAtPeace(world, vehicle)))
        {
            reason = "Nobody is ambushed in a zone at peace";
            return false;
        }

        if (haul.People.Exists(character => character.Transform.Parent?.GameObject is Transfer))
        {
            reason = "Nobody attacks a carriage or an airship";
            return false;
        }

        var ground = world.Template.Floor.GetFloor(from.X, from.Y, from.Z);
        var surface = world.Water?.GetWaterSurface(from, out _) ?? world.Template.OceanLevel;
        var atSea = IsOpenWater(world, from, surface);
        if (from.Z - Math.Max(ground, atSea ? surface : ground) > 12f)
        {
            reason = "Raiders wait until the carrier is back on the ground";
            return false;
        }

        if (!atSea && IsSettlement(target))
        {
            reason = "Raiders keep away from settlements";
            return false;
        }

        var speed = trip.Velocity.Length();
        var distance = (atSea ? SeaDistance : LandDistance) + speed * 2f;
        if (FindPlace(world, from, trip.Velocity, distance, atSea, surface) is not { } place)
            return false;

        var level = (byte)Math.Clamp(haul.People.Max(character => character.Level) + Config.LevelOffset, 1, byte.MaxValue);
        var ids = atSea ? [PackRaidRules.GhostShip] : PackRaidRules.BandFor(level).NpcIds;
        var size = atSea ? PackRaidRules.FleetSize(haul.Packs, Config) : PackRaidRules.GroupSize(haul.Packs, haul.People.Count, Config);
        var raid = new Raid { Id = _nextRaidId++, LeaderName = haul.Leader.Name, AtSea = atSea, StartedAt = now, LastContactAt = now, PackIds = haul.PackIds };
        raid.People.UnionWith(haul.People.Select(character => character.Id));
        raid.Vehicles.AddRange(haul.Vehicles);
        for (var i = 0; i < size; i++)
        {
            var spot = PackRaidRules.PlaceInGroup(new Vector2(place.X, place.Y), i, atSea ? 45f : 2.5f);
            if (PlaceAt(world, spot, from.Z, atSea, surface) is not { } at)
                at = place;
            if (Spawn(world, ids[i % ids.Length], at, level, atSea ? Config.FastestRaider : speed) is { } npc)
                raid.Raiders.Add(npc);
        }

        if (raid.Raiders.Count == 0)
        {
            reason = "The raiders could not be placed";
            Logger.Warn($"[RAID] No raider of {string.Join(", ", ids)} could be placed at {place}");
            return false;
        }

        _raids.Add(raid);
        _started++;
        Hunt(world, raid);
        foreach (var character in haul.People)
            character.SendMessage(atSea ? "A ghost ship is after your cargo!" : "Raiders are after your trade pack!");
        Logger.Info($"[RAID] {raid.LeaderName} with {haul.People.Count} players and {haul.Packs} packs is ambushed by {raid.Raiders.Count} level {level} {(atSea ? "ghost ships" : "raiders")} at {from.X:F0} {from.Y:F0} after {trip.Travelled:F0} m");
        return true;
    }

    private static bool IsDeep(WorldInstance world, float x, float y, float surface)
    {
        return surface - world.Template.GetHeight(x, y) >= SeaDepth;
    }

    /// <summary>The sea is deep on most sides, a river is not</summary>
    private static bool IsOpenWater(WorldInstance world, Vector3 at, float surface)
    {
        if (at.Z > surface + 12f || !IsDeep(world, at.X, at.Y, surface))
            return false;

        var sides = 0;
        foreach (var (dx, dy) in (ReadOnlySpan<(float, float)>)[(60f, 0f), (-60f, 0f), (0f, 60f), (0f, -60f)])
        {
            if (IsDeep(world, at.X + dx, at.Y + dy, surface))
                sides++;
        }

        return sides >= 3;
    }

    private static bool IsSettlement(Unit unit)
    {
        return WorldManager.GetAround<Npc>(unit, 45f).Count(npc => !npc.IsDead && !npc.CanAttack(unit) && npc.Faction?.Id != Models.StaticValues.FactionsEnum.Monstrosity
            && npc.Faction?.Id != Models.StaticValues.FactionsEnum.Animal) >= SettlementSize;
    }

    private static Vector3? FindPlace(WorldInstance world, Vector3 from, Vector2 heading, float distance, bool atSea, float surface)
    {
        foreach (var spot in PackRaidRules.Places(new Vector2(from.X, from.Y), heading, distance))
        {
            if (PlaceAt(world, spot, from.Z, atSea, surface) is { } place)
                return place;
        }

        return null;
    }

    private static Vector3? PlaceAt(WorldInstance world, Vector2 spot, float nearHeight, bool atSea, float surface)
    {
        if (IsAtPeace(world, new Vector3(spot, nearHeight)))
            return null;

        if (atSea)
            return IsDeep(world, spot.X, spot.Y, surface) ? new Vector3(spot, surface - ShipDraught) : null;

        var floor = world.Template.Floor.GetFloor(spot.X, spot.Y, nearHeight + 1f);
        if (floor <= 0f || MathF.Abs(floor - nearHeight) > 10f)
            return null;

        var place = new Vector3(spot, floor);
        return world.IsWater(place with { Z = floor + 0.5f }) ? null : place;
    }

    private static Npc Spawn(WorldInstance world, uint npcId, Vector3 place, byte level, float carrierSpeed)
    {
        var template = new NpcSpawnerTemplate(npcId, npcId) { SpawnDelayMin = 0f, SpawnDelayMax = 0f };
        var spawner = new NpcSpawner
        {
            ParentWorld = world,
            SpawnerId = npcId,
            UnitId = npcId,
            Template = template,
            StaysDead = true,
            Prepare = npc => Arm(npc, level, carrierSpeed),
            Position = new WorldSpawnPosition
            {
                WorldId = world.Id,
                ZoneId = WorldManager.Instance.GetZoneId(world.Template, place.X, place.Y),
                X = place.X,
                Y = place.Y,
                Z = place.Z,
                Yaw = Random.Shared.NextSingle() * MathF.Tau
            }
        };

        var npcs = template.Npcs[0].Spawn(spawner);
        if (npcs is not { Count: > 0 })
            return null;

        spawner.SpawnedNpcs.TryAdd(spawner.SpawnerId, npcs);
        return npcs[0];
    }

    private static void Strengthen(Npc npc, UnitAttribute attribute, UnitModifierType type, int value)
    {
        if (value != 0)
            npc.AddBonus(0, new Bonus { Template = new BonusTemplate { Attribute = attribute, ModifierType = type, Value = value }, Value = value });
    }

    /// <summary>
    /// Gives a raider the level of its victims and lets it keep up with them
    /// </summary>
    private static void Arm(Npc npc, byte level, float carrierSpeed)
    {
        npc.Level = level;
        npc.GivesNothing = Config.NoRewards;
        npc.HuntDistance = HuntRange;
        // The guns of a ghost ship do not reach what is right next to it
        if (npc.TemplateId == PackRaidRules.GhostShip)
        {
            npc.FightDistance = ShipFightDistance;
            Strengthen(npc, UnitAttribute.MaxHealth, UnitModifierType.Percent, Math.Clamp(Config.ShipHealth, 1, 1000) - 100);
        }

        npc.IsInBattle = true;
        var bonus = PackRaidRules.SpeedBonus(carrierSpeed, npc.BaseMoveSpeed, Config.FastestRaider);
        npc.IsInBattle = false;
        Strengthen(npc, UnitAttribute.MoveSpeedMul, UnitModifierType.Value, bonus);

        npc.Hp = npc.MaxHp;
        npc.Mp = npc.MaxMp;
    }

    private static bool IsAlive(Npc npc)
    {
        return npc is { IsDead: false, IsDeleted: false } && npc.ObjId != 0;
    }

    /// <summary>
    /// Points the raiders at whoever is left of the travellers. Without this they would go home after a few meters.
    /// </summary>
    /// <returns>True while somebody is in reach</returns>
    private static bool Hunt(WorldInstance world, Raid raid)
    {
        var people = PeopleLeft(world, raid);
        var vehicles = raid.Vehicles.Where(vehicle => vehicle.Region != null && !vehicle.IsDead).ToList();
        var safe = people.Cast<Unit>().Concat(vehicles).Where(unit => IsAtPeace(world, unit)).ToHashSet();
        var contact = false;
        for (var i = 0; i < raid.Raiders.Count; i++)
        {
            var npc = raid.Raiders[i];
            if (!IsAlive(npc) || npc.Ai == null)
                continue;

            // Wherever a raider is, it does not want to go back
            var here = npc.Transform.World.Position;
            npc.Ai.HomePosition = here;
            npc.Ai.IdlePosition = here;

            foreach (var unit in safe)
                npc.ClearAggroOfUnit(unit);

            // Ghost ships and every second bandit go for the vehicle, the others for the people
            var targets = people.Cast<Unit>().Concat(vehicles)
                .Where(unit => !safe.Contains(unit) && Vector3.Distance(unit.Transform.World.Position, here) <= HuntRange)
                .OrderBy(unit => unit is Slave == (raid.AtSea || i % 2 == 1) ? 0 : 1)
                .ThenBy(unit => Vector3.DistanceSquared(unit.Transform.World.Position, here))
                .ToList();
            if (targets.Count == 0)
                continue;

            contact = true;
            if (npc.AggroTable.IsEmpty)
            {
                npc.AddUnitAggro(AggroKind.Damage, targets[0], 100);
                for (var j = 1; j < targets.Count; j++)
                    npc.AddUnitAggro(AggroKind.Damage, targets[j], 10);
            }

            // Right after the spawn the AI does not listen yet, so it is told again and again like a hit would do
            npc.Ai.OnAggroTargetChanged();
        }

        return contact;
    }

    /// <summary>Everybody of an ambush who can still be attacked</summary>
    private static List<Character> PeopleLeft(WorldInstance world, Raid raid)
    {
        return raid.People.Select(id => WorldManager.Instance.GetCharacterById(id))
            .Where(character => character is { IsOnline: true, IsDead: false } && character.ParentWorld == world).ToList();
    }

    /// <summary>
    /// Sends raiders away who stand in a zone at peace, and all of them once everybody they are after is in one
    /// </summary>
    /// <returns>True when that ended the ambush</returns>
    private static bool EndsInPeace(WorldInstance world, Raid raid)
    {
        var people = PeopleLeft(world, raid);
        var allSafe = people.Count > 0 && people.TrueForAll(character => IsAtPeace(world, character));
        foreach (var npc in raid.Raiders.Where(IsAlive).Where(npc => allSafe || IsAtPeace(world, npc)).ToList())
        {
            SendAway(npc);
            raid.Raiders.Remove(npc);
        }

        return !raid.Raiders.Exists(IsAlive);
    }

    /// <returns>False once the ambush is over</returns>
    private bool Continue(WorldInstance world, Raid raid, DateTime now)
    {
        if (!raid.Raiders.Exists(IsAlive))
        {
            _won++;
            foreach (var id in raid.People)
                _rest.Begin(id, now, Config.RestMinutes);
            End(raid, "beat the raiders", "You fought off the raiders. They will not be back for a while.", Config.NextAfterMin, Config.NextAfterMax);
            return false;
        }

        if (EndsInPeace(world, raid))
        {
            _escaped++;
            End(raid, "came to a zone at peace", "The raiders do not enter a zone at peace.", Config.NextAfterEscape, Config.NextAfterEscape * 2);
            return false;
        }

        if (Hunt(world, raid))
            raid.LastContactAt = now;
        var lying = Steal(world, raid, now);
        if (lying > 0)
            raid.LastContactAt = now;

        if (now - raid.LastContactAt < s_patience && now - raid.StartedAt < TimeSpan.FromMinutes(Math.Max(1, Config.MaxMinutes)))
            return true;

        if (raid.Stolen > 0)
        {
            End(raid, "were robbed", "The raiders are gone.", Config.NextAfterMin, Config.NextAfterMax);
        }
        else
        {
            _escaped++;
            End(raid, "got away", "The raiders lost your trail, but there may be more of them.", Config.NextAfterEscape, Config.NextAfterEscape * 2);
        }

        return false;
    }

    /// <summary>
    /// Raiders carry off packs that lie next to them for a while
    /// </summary>
    /// <returns>How many packs still lie there</returns>
    private int Steal(WorldInstance world, Raid raid, DateTime now)
    {
        if (Config.StealSeconds <= 0)
            return 0;

        var packs = new Dictionary<uint, Doodad>();
        foreach (var npc in raid.Raiders.Where(IsAlive))
        {
            foreach (var doodad in WorldManager.GetAround<Doodad>(npc, raid.AtSea ? SeaStealRange : StealRange))
            {
                if (doodad.ItemId > 0 && doodad.ParentObjId == 0 && !IsAtPeace(world, doodad.Transform.World.Position) && (raid.PackIds.Contains(doodad.ItemId) || raid.People.Contains(OwnerOf(doodad))) && IsPack(ItemManager.Instance.GetItemByItemId(doodad.ItemId)))
                    packs[doodad.ObjId] = doodad;
            }
        }

        foreach (var gone in raid.LyingSince.Keys.Where(id => !packs.ContainsKey(id)).ToList())
            raid.LyingSince.Remove(gone);

        foreach (var (id, doodad) in packs)
        {
            if (raid.LyingSince.TryAdd(id, now))
            {
                Tell(raid, $"Pick up your trade pack, the raiders take it in {Config.StealSeconds} seconds!");
                continue;
            }

            if (!PackRaidRules.IsStolen(raid.LyingSince[id], now, Config.StealSeconds))
                continue;

            raid.LyingSince.Remove(id);
            raid.Stolen++;
            _stolen++;
            Logger.Info($"[RAID] A pack of {raid.LeaderName}, item {doodad.ItemTemplateId}, was stolen at {doodad.Transform.World.Position.X:F0} {doodad.Transform.World.Position.Y:F0}");
            doodad.Delete();
            Tell(raid, "The raiders carried off a trade pack!");
        }

        return raid.LyingSince.Count;
    }

    private static uint OwnerOf(Doodad doodad)
    {
        return (uint)(ItemManager.Instance.GetItemByItemId(doodad.ItemId)?.OwnerId ?? doodad.OwnerId);
    }

    private void End(Raid raid, string outcome, string message, int from, int to)
    {
        Tell(raid, message);
        foreach (var id in raid.People)
        {
            if (!_trips.TryGetValue(id, out var trip) || trip.Fate == Fate.Spared)
                continue;
            trip.Fate = Fate.Undecided;
            Postpone(trip, from, to);
        }
        Logger.Info($"[RAID] {raid.LeaderName} and company {outcome} after {(DateTime.UtcNow - raid.StartedAt).TotalSeconds:F0} seconds, {raid.Raiders.Count(IsAlive)} of {raid.Raiders.Count} raiders left, {raid.Stolen} packs stolen");
    }

    private static void Tell(Raid raid, string message)
    {
        foreach (var id in raid.People)
            WorldManager.Instance.GetCharacterById(id)?.SendMessage(message);
    }

    private static void SendAway(Raid raid)
    {
        foreach (var npc in raid.Raiders.Where(IsAlive))
            SendAway(npc);
    }

    private static void SendAway(Npc npc)
    {
        npc.Despawn = DateTime.UtcNow;
        npc.ParentWorld?.SpawnManager?.AddDespawn(npc);
    }

    #endregion
}
