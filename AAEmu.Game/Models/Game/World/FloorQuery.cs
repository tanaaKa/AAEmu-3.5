using System.Numerics;

using AAEmu.Game.Physics.Static;

namespace AAEmu.Game.Models.Game.World;

/// <summary>
/// Finds the height of the floor for whoever is not an NPC. Of several floors above each other the one nearest to a given height counts.
/// </summary>
/// <param name="template">The world to look in</param>
/// <param name="geometry">Buildings, bridges and rocks, null to do without them</param>
public sealed class FloorQuery(WorldTemplate template, StaticGeometryManager geometry = null)
{
    /// <summary>
    /// Terrain this close to the asked height is the floor, nothing else needs to be searched
    /// </summary>
    public const float SameLevel = 3f;

    /// <summary>
    /// A floor further away belongs to another storey
    /// </summary>
    public const float SameStorey = 12f;

    /// <summary>
    /// How far above the asked height a floor may lie, for stairs and slopes
    /// </summary>
    private const float StepUp = 0.5f;

    /// <returns>The asked height itself when nothing is known about the place</returns>
    public float GetFloor(float x, float y, float near)
    {
        float? terrain = template.TryGetHeight(x, y, out var height) && height > 0f && !template.IsHole(x, y) ? height : null;
        var built = BuiltFloor(x, y, near);
        if (terrain is { } ground && MathF.Abs(ground - near) <= SameLevel)
            return built > ground ? built.Value : ground;

        // The rooms of a dungeon hang high above the terrain, which is no floor there
        if (!template.IsMainWorld && terrain < near - NpcGroundResolver.FarBelowMetres)
            terrain = null;

        return Nearest(near, built, NavigationFloor(x, y, near), terrain) ?? terrain ?? near;
    }

    /// <summary>
    /// Where something that falls from a height comes down, however deep that is
    /// </summary>
    /// <returns>Null when nothing is known about the place</returns>
    public float? GetLanding(float x, float y, float from)
    {
        var top = from + StepUp;
        float? terrain = template.TryGetHeight(x, y, out var height) && height > 0f && height <= top && !template.IsHole(x, y) ? height : null;
        if (geometry == null || !AppConfiguration.Instance.World.StaticGeometryEnabled)
            return terrain;

        var zoneKey = NpcGroundResolver.ZoneAt(template, 0, x, y);
        return zoneKey != 0 && geometry.TryFloor(template, zoneKey, x, y, top, terrain ?? 0f, out var built) ? built : terrain;
    }

    /// <summary>
    /// False while the buildings of the place are still being read. Until then their floors are missing and only the terrain is found.
    /// </summary>
    public bool IsLoaded(float x, float y)
    {
        if (geometry == null || !AppConfiguration.Instance.World.StaticGeometryEnabled)
            return true;

        var zoneKey = NpcGroundResolver.ZoneAt(template, 0, x, y);
        if (zoneKey == 0 || geometry.IsZoneReady(template, zoneKey))
            return true;

        // Starts the reading
        geometry.GetZone(template, zoneKey);
        return false;
    }

    /// <summary>
    /// Puts the points of a route on the floor
    /// </summary>
    public Queue<Vector3> PutOnFloor(IEnumerable<Vector3> route)
    {
        var result = new Queue<Vector3>();
        foreach (var point in route ?? [])
            result.Enqueue(point with { Z = GetFloor(point.X, point.Y, point.Z) });
        return result;
    }

    /// <summary>
    /// The nearest of the known floors in the same storey
    /// </summary>
    internal static float? Nearest(float near, params ReadOnlySpan<float?> floors)
    {
        float? nearest = null;
        foreach (var floor in floors)
        {
            if (floor is not { } height || MathF.Abs(height - near) > SameStorey)
                continue;
            if (nearest == null || MathF.Abs(height - near) < MathF.Abs(nearest.Value - near))
                nearest = height;
        }

        return nearest;
    }

    private float? BuiltFloor(float x, float y, float near)
    {
        if (geometry == null || !AppConfiguration.Instance.World.StaticGeometryEnabled)
            return null;

        var zoneKey = NpcGroundResolver.ZoneAt(template, 0, x, y);
        return zoneKey != 0 && geometry.TryFloor(template, zoneKey, x, y, near + StepUp, near - SameStorey, out var floor) ? floor : null;
    }

    private float? NavigationFloor(float x, float y, float near)
    {
        if (template.GeoData == null || !AppConfiguration.Instance.World.GeoDataMode)
            return null;

        // The triangles lie under the open sky, in caves and halls there are only points
        var place = new Vector3(x, y, near);
        return Nearest(near,
            template.GeoData.TryGroundNear(x, y, near, out var ground) ? ground : null,
            template.GetBaiByPos(place)?.Nav.IndoorFloor(place, SameStorey));
    }
}
