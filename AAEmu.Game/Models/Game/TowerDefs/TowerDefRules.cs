
using System.Numerics;

namespace AAEmu.Game.Models.Game.TowerDefs;

/// <summary>
/// The decisions about rifts that need no game state, so they can be tested on their own
/// </summary>
public static class TowerDefRules
{
    /// <summary>
    /// Whether the clock of the game has passed a time of day since the last look, also over midnight
    /// </summary>
    /// <param name="last">Hour at the last look</param>
    /// <param name="now">Hour now</param>
    /// <param name="time">The hour to wait for</param>
    /// <returns>False when the clock stands still or was set back</returns>
    public static bool HasPassed(float last, float now, float time)
    {
        var gone = HoursUntil(last, now);
        var until = HoursUntil(last, time);
        return gone is > 0f and < 12f && until > 0f && until <= gone;
    }

    /// <summary>
    /// Hours of the game from one time of day to the next time it is another one
    /// </summary>
    public static float HoursUntil(float from, float to)
    {
        return ((to - from) % 24f + 24f) % 24f;
    }

    /// <summary>
    /// Whether the next wave comes
    /// </summary>
    /// <param name="left">How many of each kind of monster still have to be killed</param>
    /// <param name="needsAll">True when all kinds have to be done, false when one is enough</param>
    /// <param name="seconds">How long the wave has lasted</param>
    /// <param name="maxSeconds">The wave ends by itself after this long, 0 for never</param>
    public static bool IsWaveOver(IReadOnlyCollection<int> left, bool needsAll, double seconds, double maxSeconds)
    {
        if (maxSeconds > 0 && seconds >= maxSeconds)
            return true;
        return left.Count > 0 && (needsAll ? left.All(count => count <= 0) : left.Any(count => count <= 0));
    }

    /// <summary>
    /// Finds the npcs that stand at an event all day although they only belong there while it goes on. What stands on the very
    /// spot of one of its monsters belongs to it as well.
    /// </summary>
    /// <param name="spawners">Npc and place of every spawner</param>
    /// <param name="npcs">The npcs the event is known to call</param>
    /// <param name="places">Where the event takes place</param>
    /// <param name="range">Spawners further away than this are left alone, in meters</param>
    /// <returns>Indexes into <paramref name="spawners"/></returns>
    public static List<int> FindEventSpawners(IReadOnlyList<(uint NpcId, Vector3 Place)> spawners, IReadOnlySet<uint> npcs, IReadOnlyList<Vector3> places, float range)
    {
        var near = Enumerable.Range(0, spawners.Count).Where(index => places.Any(place => IsWithin(place, spawners[index].Place, range))).ToList();
        var spots = near.Where(index => npcs.Contains(spawners[index].NpcId)).Select(index => spawners[index].Place).Distinct().ToList();
        var all = near.Where(index => spots.Exists(spot => IsWithin(spot, spawners[index].Place, 1f))).Select(index => spawners[index].NpcId).ToHashSet();
        return near.Where(index => all.Contains(spawners[index].NpcId)).ToList();
    }

    /// <summary>
    /// Shares the places where monsters come down among the portals when these open far away from them, as in Cinderstone Moor
    /// </summary>
    /// <param name="centres">Where the portals open</param>
    /// <param name="places">Where the npcs stand that call the monsters</param>
    /// <param name="range">Portals up to this far from a place stay where they are, in meters</param>
    /// <returns>A place for each portal, empty when they stay</returns>
    public static List<Vector3> FindStations(IReadOnlyList<Vector3> centres, IReadOnlyList<Vector3> places, float range)
    {
        if (centres.Count == 0 || centres.Count != places.Count || centres.Any(centre => places.Any(place => IsWithin(centre, place, range))))
            return [];

        var stations = new Vector3[centres.Count];
        var openCentres = Enumerable.Range(0, centres.Count).ToList();
        var openPlaces = places.ToList();
        while (openCentres.Count > 0)
        {
            var (centre, place) = openCentres.SelectMany(_ => openPlaces, (centre, place) => (centre, place))
                .MinBy(pair => Vector3.DistanceSquared(centres[pair.centre], pair.place));
            stations[centre] = place;
            openCentres.Remove(centre);
            openPlaces.Remove(place);
        }

        return [.. stations];
    }

    /// <summary>
    /// The next stop of a portal that has to be at its station in time
    /// </summary>
    /// <param name="secondsLeft">Time until it has to be there</param>
    /// <param name="seconds">Time of this step</param>
    public static Vector3 FlyOn(Vector3 from, Vector3 station, double secondsLeft, double seconds)
    {
        return secondsLeft <= seconds ? station : Vector3.Lerp(from, station, (float)(seconds / secondsLeft));
    }

    private static bool IsWithin(Vector3 a, Vector3 b, float range)
    {
        var x = a.X - b.X;
        var y = a.Y - b.Y;
        return x * x + y * y <= range * range;
    }

    /// <summary>
    /// The kind of monster that comes down next, the one with the most still missing
    /// </summary>
    /// <param name="monsters">For each kind how many still have to be killed and how many are alive</param>
    /// <returns>Null when enough of all kinds are there</returns>
    public static uint? PickNext(IEnumerable<(uint NpcId, int Left, int Alive)> monsters)
    {
        uint? best = null;
        var most = 0;
        foreach (var (npcId, left, alive) in monsters)
        {
            if (left - alive <= most)
                continue;
            best = npcId;
            most = left - alive;
        }

        return best;
    }
}
