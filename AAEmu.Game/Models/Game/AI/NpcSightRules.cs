using System.Numerics;

using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.AI.v2.Framework;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.AI;

/// <summary>
/// Whether floors and walls of buildings stand between a monster and somebody else. Range alone let monsters fight
/// people on another floor.
/// </summary>
public static class NpcSightRules
{
    /// <summary>Height of the eyes above the feet, in meters</summary>
    public const float EyeHeight = 1.5f;

    /// <summary>Height of the second line, for whoever has a beam or a branch in front of the face, in meters</summary>
    public const float WaistHeight = 0.8f;

    /// <summary>Closer than this they always see each other, in meters</summary>
    public const float TouchDistance = 2f;

    /// <summary>From this difference in height on there may be a floor between them, in meters</summary>
    public const float FloorGap = 2f;

    /// <summary>Every monster reaches this far up and down, in meters</summary>
    public const float LowestReach = 5f;

    /// <summary>An answer is good for this long, in milliseconds</summary>
    private const int AnswerMs = 400;

    /// <summary>
    /// Whether the way between two places is open
    /// </summary>
    /// <param name="from">The feet of the one who looks</param>
    /// <param name="to">The feet of the other one</param>
    /// <param name="wallBetween">Tells whether something solid lies between two points</param>
    /// <param name="floorBetween">Tells whether a surface to stand on lies between two points</param>
    public static bool IsClear(Vector3 from, Vector3 to, Func<Vector3, Vector3, bool> wallBetween, Func<Vector3, Vector3, bool> floorBetween)
    {
        var gap = Math.Abs(from.Z - to.Z);
        if (gap < FloorGap && Vector3.Distance(from, to) < TouchDistance)
            return true;

        return IsOpen(EyeHeight) || IsOpen(WaistHeight);

        bool IsOpen(float height)
        {
            var up = new Vector3(0f, 0f, height);
            return !wallBetween(from + up, to + up) && (gap < FloorGap || !floorBetween(from + up, to + up));
        }
    }

    /// <summary>
    /// Whether a difference in height is within a range that was measured flat, as the distance between units is
    /// </summary>
    public static bool IsInHeight(float gap, float range, float modelSize)
    {
        return Math.Abs(gap) <= Math.Max(range, LowestReach) + modelSize;
    }

    /// <summary>The same for two units</summary>
    public static bool IsInHeight(Npc npc, BaseUnit target, float range)
    {
        return !AppConfiguration.Instance.World.NpcLineOfSight
               || IsInHeight(npc.Transform.World.Position.Z - target.Transform.World.Position.Z, range, npc.ModelSize + target.ModelSize);
    }

    /// <summary>Whether a monster has nothing solid between itself and somebody else</summary>
    public static bool Sees(Npc npc, BaseUnit target)
    {
        if (!AppConfiguration.Instance.World.NpcLineOfSight || npc == null || target == null || ReferenceEquals(npc, target))
            return true;
        if (npc.ParentWorld?.Template is not { } world || WorldManager.Instance.NpcGroundResolver is not { } resolver)
            return true;

        var zoneKey = npc.Transform.ZoneId;
        return IsClear(npc.Transform.World.Position, target.Transform.World.Position,
            (from, to) => resolver.IsBetween(world, zoneKey, from, to, false),
            (from, to) => resolver.IsBetween(world, zoneKey, from, to, true));
    }

    /// <summary>The same for the enemy of a fight, who is asked for on every pass</summary>
    public static bool SeesEnemy(NpcAi ai, BaseUnit target)
    {
        var now = DateTime.UtcNow;
        if (ai._sightTarget != target.ObjId || now >= ai._sightUntil)
        {
            ai._sightTarget = target.ObjId;
            ai._sightClear = Sees(ai.Owner, target);
            ai._sightUntil = now.AddMilliseconds(AnswerMs);
        }

        return ai._sightClear;
    }
}
