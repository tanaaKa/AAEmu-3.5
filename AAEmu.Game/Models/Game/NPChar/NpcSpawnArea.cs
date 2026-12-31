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
    /// Areas with a single kind are many and only recognized by their height
    /// </summary>
    public const int MostMonstersOfOneKind = 6;

    /// <summary>
    /// A middle further above the ground than this belongs to a building or a cave
    /// </summary>
    private const float HighestMiddle = 12f;

    /// <summary>
    /// Mark in the names of spawners that are switched off
    /// </summary>
    private const string SwitchedOff = "비활성";

    /// <summary>
    /// The circles that the client draws around quest monsters rarely show a wider area for one place
    /// </summary>
    internal const float WidestRadius = 30f;

    /// <summary>
    /// Steepest ground between the middle and a spot, as height per metre
    /// </summary>
    private const float SteepestWay = 1f;

    /// <summary>
    /// How far the ground around a hill may differ from the height of the middle
    /// </summary>
    private const float SameHeight = 2f;

    /// <summary>
    /// The hill takes a good part of the area, so more spots are tried
    /// </summary>
    private const int AttemptsAroundHill = 60;

    /// <summary>
    /// Part of the area around a hill that has to be open ground
    /// </summary>
    private const float LeastOpenGround = 0.015f;

    /// <summary>Under the open sky, areas next to each other share the space between them</summary>
    public float Radius { get; private init; }

    /// <summary>In caves and buildings, where walls are close</summary>
    private float IndoorRadius { get; init; }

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

        var found = new List<(List<NpcSpawner> Kinds, NpcSpawnerTemplate Template, Vector2 Middle)>();
        foreach (var place in places.Where(p => p.NpcSpawnerIds.Count == 0 && string.IsNullOrEmpty(p.FollowPath))
                     .GroupBy(p => (p.Position.X, p.Position.Y, p.Position.Z)))
        {
            var kinds = place.DistinctBy(p => p.UnitId).ToList();
            if (templatesByKinds.TryGetValue(KeyOf(kinds.Select(p => p.UnitId)), out var template))
                found.Add((kinds, template, new Vector2(place.Key.X, place.Key.Y)));
        }

        var count = 0;
        var allMiddles = found.ToLookup(area => CellOf(area.Middle), area => area.Middle);
        var sharedMiddles = found.Where(area => area.Kinds.Count > 1).ToLookup(area => CellOf(area.Middle), area => area.Middle);
        foreach (var (kinds, template, middle) in found)
        {
            // Most places of a single kind are no areas, so they take no space from the shared ones
            var spacing = DistanceToNearest(middle, kinds.Count > 1 ? sharedMiddles : allMiddles);
            if (kinds.Count == 1)
            {
                // Most of these places are real ones, the height tells once the ground is loaded
                kinds[0].AreaIfHanging = template;
                kinds[0].AreaSpacing = spacing;
                continue;
            }

            var shares = Share(template);
            var area = Create(shares.Values.Sum(), spacing);
            foreach (var spawner in kinds)
                area.Add(spawner, template, (uint)shares[spawner.UnitId]);
            count++;
        }

        return count;
    }

    private static bool IsArea(NpcSpawnerTemplate template) =>
        template is { ActivationState: true, MaxPopulation: > 1, Npcs.Count: > 0, NpcSpawnerCategoryId: NpcSpawnerCategory.Normal } &&
        template.Npcs.All(member => member.MemberType == "Npc") &&
        !(template.Name + template.Comment).Contains(SwitchedOff);

    private static string KeyOf(IEnumerable<uint> kinds) => string.Join(',', kinds.Distinct().Order());

    private static NpcSpawnArea Create(int population, float spacing) => new()
    {
        Radius = RadiusFor(population, spacing), IndoorRadius = CrowdedRadius(population)
    };

    /// <summary>
    /// Half of the way to the next area, but wide enough for all monsters
    /// </summary>
    internal static float RadiusFor(int population, float spacing) =>
        Math.Max(CrowdedRadius(population), Math.Min(WidestRadius, spacing / 2f));

    private static float CrowdedRadius(int population) => 5f * MathF.Sqrt(population);

    private static (int X, int Y) CellOf(Vector2 middle) =>
        ((int)MathF.Floor(middle.X / (2f * WidestRadius)), (int)MathF.Floor(middle.Y / (2f * WidestRadius)));

    /// <returns>Infinity when the next one is too far away to matter</returns>
    private static float DistanceToNearest(Vector2 middle, ILookup<(int X, int Y), Vector2> middles)
    {
        var nearest = float.PositiveInfinity;
        var (cellX, cellY) = CellOf(middle);
        for (var x = cellX - 1; x <= cellX + 1; x++)
        for (var y = cellY - 1; y <= cellY + 1; y++)
            foreach (var other in middles[(x, y)])
            {
                if (other != middle)
                    nearest = Math.Min(nearest, Vector2.Distance(middle, other));
            }

        return nearest;
    }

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

    /// <summary>
    /// Turns the place of a lone monster into an area when it lies above the ground or inside a hill. Flying monsters belong up there.
    /// </summary>
    public static void MakeIfHanging(NpcSpawner spawner, NpcSpawnerTemplate template, WorldInstance world, bool canFly)
    {
        var place = new Vector3(spawner.Position.X, spawner.Position.Y, spawner.Position.Z);
        if (canFly || !TryGetOpenGround(world, place.X, place.Y, out var ground))
            return;

        var floor = world.Template.Floor.GetFloor(place.X, place.Y, place.Z);
        var isInsideHill = IsInsideHill(place.Z, ground, floor);
        if (!isInsideHill && (world.IsWater(place) || !IsHanging(place.Z - ground) || !IsHanging(place.Z - floor)))
            return;

        var population = Math.Min(template.MaxPopulation, MostMonstersOfOneKind);
        var area = Create((int)population, spawner.AreaSpacing);
        if (!isInsideHill || area.HasOpenGroundAround(world, place))
            area.Add(spawner, template, population);
    }

    /// <summary>
    /// Whether a place lies in the ground, not deeper than a hill is high
    /// </summary>
    /// <param name="floor">The floor nearest to the place, that of a cave or a cellar is close to it</param>
    internal static bool IsInsideHill(float height, float ground, float floor) =>
        IsBelowGround(height - ground) && MathF.Abs(floor - height) > FloorQuery.SameLevel;

    /// <summary>
    /// Finds the height for a monster that wanders around. It can not hover some metres above the ground, unlike a cannon on a tower that the server does not know.
    /// </summary>
    /// <param name="template">The world that the place is in</param>
    /// <param name="place">The point from the spawn file</param>
    /// <returns>The height of the place itself when it is on a floor or far above everything</returns>
    internal static float HeightForWanderer(WorldTemplate template, Vector3 place)
    {
        if (!template.TryGetHeight(place.X, place.Y, out var ground) || ground <= 0f || !IsHanging(place.Z - ground))
            return place.Z;
        if (!template.Floor.IsLoaded(place.X, place.Y))
            return place.Z;
        var floor = template.Floor.GetFloor(place.X, place.Y, place.Z);
        return IsHanging(place.Z - floor) ? floor : place.Z;
    }

    internal static bool IsHanging(float height) => height is > 1f and < HighestMiddle;

    /// <summary>Monsters less deep in the ground are put on top of it when they spawn</summary>
    internal static bool IsBelowGround(float height) => height is < -FloorQuery.SameLevel and > -HighestMiddle;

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
        if (!isOutside && !canFly && IsBelowGround(middle.Z - middleGround) &&
            IsInsideHill(middle.Z, middleGround, world.Template.Floor.GetFloor(middle.X, middle.Y, middle.Z)))
            return FindSpotAroundHill(world, middle, isFree);

        if (!isOutside)
            middleGround = world.Template.Floor.GetFloor(middle.X, middle.Y, middle.Z);

        for (var attempt = 0; attempt < 30; attempt++)
        {
            var angle = Random.Shared.NextSingle() * MathF.Tau;
            var distance = (isOutside ? Radius : IndoorRadius) * MathF.Sqrt(Random.Shared.NextSingle());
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
            // A middle on a steep place has no good way at all, then the last attempts do without
            if (attempt < 20 && isOutside && !isInWater && !canFly && !IsWalkable(world, middle, new Vector2(x, y)))
                continue;
            if (isFree(spot))
                return spot;
        }

        return null;
    }

    /// <summary>
    /// Looks for a spot on level ground as high as the middle, shallow water included
    /// </summary>
    private Vector3? FindSpotAroundHill(WorldInstance world, Vector3 middle, Func<Vector3, bool> isFree)
    {
        for (var attempt = 0; attempt < AttemptsAroundHill; attempt++)
        {
            var angle = Random.Shared.NextSingle() * MathF.Tau;
            var distance = Radius * MathF.Sqrt(Random.Shared.NextSingle());
            if (GetSpotAroundHill(world, middle, distance * MathF.Cos(angle), distance * MathF.Sin(angle)) is { } spot && isFree(spot))
                return spot;
        }

        return null;
    }

    private static Vector3? GetSpotAroundHill(WorldInstance world, Vector3 middle, float offsetX, float offsetY)
    {
        var x = middle.X + offsetX;
        var y = middle.Y + offsetY;
        if (!TryGetOpenGround(world, x, y, out var ground) || MathF.Abs(ground - middle.Z) > SameHeight || !IsLevel(world, x, y, ground))
            return null;
        if (MathF.Abs(world.Template.Floor.GetFloor(x, y, ground) - ground) > 0.7f || world.IsWater(new Vector3(x, y, ground + 1f)))
            return null;
        return new Vector3(x, y, ground);
    }

    /// <summary>
    /// A lone monster without open ground at its height lives in a cave that the server does not know
    /// </summary>
    private bool HasOpenGroundAround(WorldInstance world, Vector3 middle)
    {
        const float Step = 3f;
        var spots = 0;
        var all = 0;
        for (var x = -Radius; x <= Radius; x += Step)
        for (var y = -Radius; y <= Radius; y += Step)
        {
            if (x * x + y * y > Radius * Radius)
                continue;
            all++;
            if (GetSpotAroundHill(world, middle, x, y) != null)
                spots++;
        }

        return spots > all * LeastOpenGround;
    }

    private static bool IsLevel(WorldInstance world, float x, float y, float ground)
    {
        const float Step = 2f;
        foreach (var (dx, dy) in ((float, float)[])[(Step, 0f), (-Step, 0f), (0f, Step), (0f, -Step)])
        {
            if (!TryGetOpenGround(world, x + dx, y + dy, out var next) || MathF.Abs(next - ground) > Step * SteepestWay)
                return false;
        }

        return true;
    }

    /// <summary>
    /// A step up or down that is too big for the distance is a cliff or another storey
    /// </summary>
    internal static bool IsReachable(float climb, float distance, bool isOutside) =>
        MathF.Abs(climb) <= (isOutside ? 1f + distance * 0.6f : 1f);

    /// <summary>
    /// Looks for walls of rock on the straight way from the middle and around the spot
    /// </summary>
    private static bool IsWalkable(WorldInstance world, Vector3 middle, Vector2 spot)
    {
        const float Step = 2f;
        var start = new Vector2(middle.X, middle.Y);
        var length = Vector2.Distance(start, spot);
        var direction = length > 0f ? (spot - start) / length : Vector2.UnitX;
        if (!TryGetOpenGround(world, start.X, start.Y, out var last))
            return false;

        // One step more than the way, the spot must not be at the foot of a wall
        for (var way = Step; way < length + 2f * Step; way += Step)
        {
            var point = start + direction * way;
            if (!TryGetOpenGround(world, point.X, point.Y, out var ground) || MathF.Abs(ground - last) > Step * SteepestWay)
                return false;
            last = ground;
        }

        return true;
    }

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
