using System.Numerics;

namespace AAEmu.Game.Models.Game.Trading;

/// <summary>Who ambushes carriers of a level range</summary>
/// <param name="Level">The level these npcs have in the game data</param>
/// <param name="NpcIds">The npcs a group is made of, one after the other</param>
public sealed record PackRaidBand(int Level, uint[] NpcIds);

/// <summary>
/// The decisions about ambushes on trade packs that need no game state, so they can be tested on their own
/// </summary>
public static class PackRaidRules
{
    /// <summary>Somebody who covers more than this in a second was moved by the server and did not travel, in meters</summary>
    public const float FastestTravel = 45f;

    /// <summary>Epherium Ghost Ship, its guns hit ships and swimmers. The other ghost ships hand out a quest when they are fought.</summary>
    public const uint GhostShip = 15449;

    /// <summary>
    /// Bandits of the game data from the first zones up. The ones made for level 50 hit three to five times as hard
    /// because they are meant for groups, so the pirates come along in all the higher levels.
    /// </summary>
    public static readonly PackRaidBand[] Bands =
    [
        new(8, [277, 268, 270, 276]),
        new(16, [698, 672, 703, 711]),
        new(27, [538, 549, 540, 550]),
        new(33, [2793, 2814, 2791, 2790])
    ];

    /// <summary>The bandits whose own level is closest to that of the carrier</summary>
    public static PackRaidBand BandFor(int level)
    {
        return Bands.MinBy(band => Math.Abs(band.Level - level));
    }

    /// <summary>A distance between two bounds</summary>
    /// <param name="roll">A random number from 0 to 1</param>
    public static double Between(double from, double to, double roll)
    {
        return from + Math.Max(0, to - from) * Math.Clamp(roll, 0, 1);
    }

    /// <summary>How many meters of a step count as travelled</summary>
    public static double Travelled(float distance, double seconds)
    {
        return seconds <= 0 || distance > FastestTravel * Math.Max(1, seconds) ? 0 : distance;
    }

    /// <summary>
    /// Tells packs apart. The number of an item is given out again after the item is gone, so the time it was made counts too.
    /// </summary>
    public static ulong PackKey(ulong itemId, DateTime createdAt)
    {
        return unchecked(itemId * 0x9E3779B97F4A7C15UL ^ (ulong)createdAt.Ticks);
    }

    /// <summary>
    /// True when somebody is out with other packs than before, most of them have to be new.
    /// A pack that was dropped and picked up again does not begin a new trip.
    /// </summary>
    /// <param name="known">The packs of the trip that was already decided on</param>
    /// <param name="packs">The packs that are carried now</param>
    public static bool IsNewTrip(IReadOnlySet<ulong> known, IReadOnlySet<ulong> packs)
    {
        return packs.Count(id => !known.Contains(id)) * 2 > packs.Count;
    }

    /// <summary>
    /// How many raiders come
    /// </summary>
    /// <param name="packs">The packs that are carried</param>
    /// <param name="people">The players who travel together</param>
    public static int GroupSize(int packs, int people, PackRaidConfig config)
    {
        var size = config.Raiders + Math.Max(0, people - 1) * config.RaidersPerPlayer + Math.Max(0, packs - 1) * config.RaidersPerPack;
        return (int)Math.Clamp(Math.Floor(size), 1, Math.Max(1, config.MaxRaiders));
    }

    /// <summary>
    /// How many ghost ships come. One more for every <see cref="PackRaidConfig.PacksPerShip"/> packs.
    /// </summary>
    public static int FleetSize(int packs, PackRaidConfig config)
    {
        var more = config.PacksPerShip <= 0 ? 0 : Math.Max(0, packs - 1) / config.PacksPerShip;
        return Math.Clamp(1 + more, 1, Math.Max(1, config.MaxShips));
    }

    /// <summary>
    /// How much faster a raider has to run, in thousandths. It is a little faster than the carrier or as fast as the limit allows.
    /// </summary>
    public static int SpeedBonus(float carrierSpeed, float ownSpeed, float fastest)
    {
        if (ownSpeed <= 0.1f)
            return 0;

        var wanted = Math.Min(carrierSpeed * 1.15f, fastest);
        return wanted <= ownSpeed ? 0 : (int)MathF.Ceiling((wanted / ownSpeed - 1f) * 1000f);
    }

    /// <summary>
    /// Where raiders may lie in wait, the best places first. They wait ahead of the carrier, then at its sides and last behind it.
    /// </summary>
    /// <param name="from">Where the carrier is</param>
    /// <param name="heading">Where it goes, any direction when it stands</param>
    /// <param name="distance">How far away they wait</param>
    public static IEnumerable<Vector2> Places(Vector2 from, Vector2 heading, float distance)
    {
        var angle = heading.LengthSquared() < 0.01f ? 0f : MathF.Atan2(heading.Y, heading.X);
        foreach (var degrees in (int[])[0, 25, -25, 50, -50, 80, -80, 115, -115, 150, -150, 180])
        {
            var turned = angle + degrees * MathF.PI / 180f;
            yield return from + new Vector2(MathF.Cos(turned), MathF.Sin(turned)) * distance;
        }
    }

    /// <summary>The place of one raider of a group, spread in rings around the middle</summary>
    public static Vector2 PlaceInGroup(Vector2 middle, int index, float spacing)
    {
        if (index <= 0)
            return middle;

        var ring = 1 + (index - 1) / 6;
        var angle = (index - 1) % 6 * MathF.Tau / 6f + ring * 0.5f;
        return middle + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spacing * ring;
    }

    /// <summary>True once raiders stood by a dropped pack long enough to carry it off</summary>
    public static bool IsStolen(DateTime lyingSince, DateTime now, int stealSeconds)
    {
        return stealSeconds > 0 && now - lyingSince >= TimeSpan.FromSeconds(stealSeconds);
    }
}
