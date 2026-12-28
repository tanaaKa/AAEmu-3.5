using System.Numerics;

using AAEmu.Commons.Utils;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.NPChar;

/// <summary>
/// An area in which several kinds of monsters live together. The client only knows its middle, which often lies some metres above the ground.
/// </summary>
public sealed class NpcSpawnArea
{
    /// <summary>
    /// The real outlines are unknown, so a big area is not filled with all of its monsters around the middle
    /// </summary>
    public const int MostMonsters = 12;

    /// <summary>
    /// A middle further above the ground than this belongs to a building or a cave
    /// </summary>
    private const float HighestMiddle = 12f;

    /// <summary>
    /// Mark in the names of spawners that are switched off
    /// </summary>
    private const string SwitchedOff = "비활성";

    public float Radius { get; private init; }

    /// <summary>One spawner for each kind of monster</summary>
    public List<NpcSpawner> Spawners { get; } = [];

    /// <summary>
    /// Finds the places of a spawn file on which several kinds of monsters share one point and turns them into areas
    /// </summary>
    /// <returns>How many areas were made</returns>
    public static int MakeAreas(IEnumerable<NpcSpawner> places, IEnumerable<NpcSpawnerTemplate> templates)
    {
        var templatesByKinds = new Dictionary<string, NpcSpawnerTemplate>();
        foreach (var template in templates.Where(IsArea))
        {
            var key = KeyOf(template.Npcs.Select(member => member.MemberId));
            if (!templatesByKinds.TryGetValue(key, out var known) ||
                (template.MaxPopulation, template.Id).CompareTo((known.MaxPopulation, known.Id)) < 0)
                templatesByKinds[key] = template;
        }

        var count = 0;
        foreach (var place in places.Where(p => p.NpcSpawnerIds.Count == 0 && string.IsNullOrEmpty(p.FollowPath))
                     .GroupBy(p => (p.Position.X, p.Position.Y, p.Position.Z)))
        {
            var kinds = place.DistinctBy(p => p.UnitId).ToList();
            if (kinds.Count < 2 || !templatesByKinds.TryGetValue(KeyOf(kinds.Select(p => p.UnitId)), out var template))
                continue;

            var shares = Share(template);
            var area = new NpcSpawnArea { Radius = RadiusFor(shares.Values.Sum()) };
            foreach (var spawner in kinds)
                area.Add(spawner, template, (uint)shares[spawner.UnitId]);
            count++;
        }

        return count;
    }

    private static bool IsArea(NpcSpawnerTemplate template) =>
        template is { ActivationState: true, MaxPopulation: > 1, Npcs.Count: > 1 } &&
        template.Npcs.All(member => member.MemberType == "Npc") &&
        !(template.Name + template.Comment).Contains(SwitchedOff);

    private static string KeyOf(IEnumerable<uint> kinds) => string.Join(',', kinds.Distinct().Order());

    internal static float RadiusFor(int population) => 5f * MathF.Sqrt(population);

    /// <summary>
    /// Splits the monsters of an area between its kinds by weight. Every kind gets at least one.
    /// </summary>
    internal static Dictionary<uint, int> Share(NpcSpawnerTemplate template)
    {
        var weights = template.Npcs.GroupBy(member => member.MemberId)
            .ToDictionary(kind => kind.Key, kind => Math.Max(0.01f, kind.Sum(member => member.Weight)));
        var total = Math.Min((int)template.MaxPopulation, MostMonsters);
        if (template.SuspendSpawnCount > 0)
            total = Math.Min(total, (int)template.SuspendSpawnCount);

        var shares = weights.Keys.ToDictionary(kind => kind, _ => 1);
        for (var left = total - shares.Count; left > 0; left--)
            shares[weights.Keys.MaxBy(kind => weights[kind] / (shares[kind] + 0.5f))]++;
        return shares;
    }

    private void Add(NpcSpawner spawner, NpcSpawnerTemplate template, uint population)
    {
        var own = Helpers.Clone(template);
        own.Npcs = [new NpcSpawnerNpc(template.Id, spawner.UnitId) { Weight = 1f }];
        own.MaxPopulation = population;
        own.MinPopulation = 0;
        own.SuspendSpawnCount = 0;
        spawner.Template = own;
        spawner.SpawnerId = template.Id;
        spawner.NpcSpawnerIds = [template.Id];
        spawner.InitializeSpawnableNpcs(own);
        spawner.Area = this;
        Spawners.Add(spawner);
    }

    /// <summary>
    /// Looks for a free spot on the ground of the area
    /// </summary>
    /// <param name="world">The world that the area is in</param>
    /// <param name="middle">The point from the spawn file</param>
    /// <param name="canFly">Flying monsters keep the height of the middle over the ground</param>
    /// <param name="isFree">False for a spot next to another monster</param>
    /// <returns>Null when there is no such spot</returns>
    public Vector3? FindSpot(WorldInstance world, Vector3 middle, bool canFly, Func<Vector3, bool> isFree)
    {
        var isInWater = world.IsWater(middle);
        var isOutside = TryGetOpenGround(world, middle.X, middle.Y, out var middleGround) &&
                        middle.Z - middleGround is > -2f and < HighestMiddle;
        if (!isOutside)
            middleGround = world.Template.Floor.GetFloor(middle.X, middle.Y, middle.Z);

        for (var attempt = 0; attempt < 30; attempt++)
        {
            var angle = Random.Shared.NextSingle() * MathF.Tau;
            var distance = Radius * MathF.Sqrt(Random.Shared.NextSingle());
            var x = middle.X + distance * MathF.Cos(angle);
            var y = middle.Y + distance * MathF.Sin(angle);

            float ground;
            if (isOutside)
            {
                // A spot below or on top of a rock is not taken
                if (!TryGetOpenGround(world, x, y, out ground) || MathF.Abs(world.Template.Floor.GetFloor(x, y, ground) - ground) > 0.7f)
                    continue;
            }
            else
                ground = world.Template.Floor.GetFloor(x, y, middleGround);

            // Swimmers stay in the water at their height, everyone else stays out of it
            var spot = new Vector3(x, y, isInWater ? middle.Z : canFly ? ground + middle.Z - middleGround : ground);
            if (isInWater ? ground > middle.Z || !world.IsWater(spot) : world.IsWater(spot with { Z = ground + 1f }))
                continue;
            if (!isInWater && !IsReachable(ground - middleGround, distance, isOutside))
                continue;
            if (isFree(spot))
                return spot;
        }

        return null;
    }

    /// <summary>
    /// A step up or down that is too big for the distance is a cliff or another storey
    /// </summary>
    internal static bool IsReachable(float climb, float distance, bool isOutside) =>
        MathF.Abs(climb) <= (isOutside ? 1f + distance * 0.6f : 1f);

    /// <summary>
    /// The first monster of a kind comes even when no spot was found. It stands in the middle, but on the ground.
    /// </summary>
    public static Vector3 GroundBelow(WorldInstance world, Vector3 middle, bool canFly)
    {
        if (canFly || world.IsWater(middle))
            return middle;
        if (TryGetOpenGround(world, middle.X, middle.Y, out var ground) && middle.Z - ground is > -2f and < HighestMiddle)
            return middle with { Z = ground };
        return middle with { Z = world.Template.Floor.GetFloor(middle.X, middle.Y, middle.Z) };
    }

    private static bool TryGetOpenGround(WorldInstance world, float x, float y, out float ground) =>
        world.Template.TryGetHeight(x, y, out ground) && ground > 0f;
}
