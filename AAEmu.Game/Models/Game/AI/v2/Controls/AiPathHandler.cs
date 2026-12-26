using System.Globalization;
using System.Numerics;

using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.AI.Utils;
using AAEmu.Game.Models.Game.AI.v2.Framework;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.AI.v2.Controls;

public class AiPathHandler(NpcAi aiOwner)
{
    private const float MaxGroundDifference = 2f;

    public NpcAi Owner { get; } = aiOwner;

    /// <summary>
    /// Loaded AI Path Points
    /// </summary>
    public List<AiPathPoint> AiPathPoints { get; set; } = [];

    /// <summary>
    /// Queue of locations to go to next
    /// </summary>
    public Queue<AiPathPoint> AiPathPointsRemaining { get; set; } = new();

    public bool AiPathLooping { get; set; } = true; // Needs to be set to true to trigger initial loading into queue
    /// <summary>
    /// Speed multiplier when moving on the Path
    /// </summary>
    public float AiPathSpeed { get; set; } = 1f;

    /// <summary>
    /// Stance to use when moving on the Path; 5-walk, 4-run, 3-stand still
    /// </summary>
    public byte AiPathActorFlags { get; set; } = 4;

    /// <summary>
    /// Currently targeted position for path movement
    /// </summary>
    public Vector3 TargetPosition { get; set; } = Vector3.Zero;

    /// <summary>
    /// Walks a route now instead of whatever was left of the one before. The speed and the stance are set by whoever loads the route.
    /// </summary>
    /// <param name="points">The points of the route</param>
    /// <param name="endAction">What to do at the end</param>
    /// <param name="loop">True to walk the route again and again</param>
    public void StartRoute(List<AiPathPoint> points, AiPathPointAction endAction, bool loop)
    {
        var route = new Queue<AiPathPoint>();
        var first = GetFirstPoint(points, Owner.Owner.Transform.World.Position);
        for (var i = 0; i < points.Count; i++)
        {
            // Settings such as the speed count even when they stand before the first point
            if (i >= first || points[i].Position.Equals(Vector3.Zero))
                route.Enqueue(points[i]);
        }

        if (endAction != AiPathPointAction.None)
            route.Enqueue(new AiPathPoint { Position = Vector3.Zero, Action = endAction, Param = string.Empty });

        if (loop)
        {
            AiPathPoints = [new AiPathPoint { Position = Vector3.Zero, Action = AiPathPointAction.EnableLoop, Param = string.Empty }, .. points];
            AiPathLooping = true;
        }

        TargetPosition = Vector3.Zero;
        AiPathPointsRemaining = route;
    }

    /// <summary>
    /// Finds the point at which somebody joins a route without walking back
    /// </summary>
    /// <param name="points">The points of the route</param>
    /// <param name="position">Where the walker stands</param>
    /// <returns>Index of the point to walk to first</returns>
    public static int GetFirstPoint(List<AiPathPoint> points, Vector3 position)
    {
        var first = 0;
        var nearest = float.MaxValue;
        var last = -1;
        for (var i = 0; i < points.Count; i++)
        {
            var to = points[i].Position;
            if (to.Equals(Vector3.Zero))
                continue;

            if (last < 0)
            {
                first = i;
                nearest = (to - position).Length();
                last = i;
                continue;
            }

            var from = points[last].Position;
            var leg = to - from;
            var length = leg.LengthSquared();
            var part = length > 0f ? Math.Clamp(Vector3.Dot(position - from, leg) / length, 0f, 1f) : 1f;
            var distance = (from + leg * part - position).Length();
            if (distance < nearest)
            {
                nearest = distance;
                first = part > 0f ? i : last;
            }

            last = i;
        }

        return first;
    }

    /// <summary>
    /// Checks if a point of a route is reached. The ground may be a bit higher or lower than the point.
    /// </summary>
    /// <param name="position">Where the walker stands</param>
    /// <param name="target">The point</param>
    /// <param name="range">How near is near enough</param>
    /// <returns></returns>
    public static bool HasArrived(Vector3 position, Vector3 target, float range)
    {
        return MathUtil.CalculateDistance(target, position) < range && Math.Abs(target.Z - position.Z) < range + MaxGroundDifference;
    }

    /// <summary>
    /// Does path movement and dequeuing as needed
    /// </summary>
    /// <param name="delta"></param>
    /// <returns>Returns true as long as there is still unhandled path movement</returns>
    public bool RunCurrentPath(TimeSpan delta)
    {
        // Queue empty? refill!
        // Refill closed routes each time the queue drains (designer PathType 0); do not clear AiPathLooping here.
        if (AiPathPointsRemaining.Count <= 0 && AiPathPoints.Count > 0 && AiPathLooping)
        {
            foreach (var aiPathPoint in AiPathPoints)
                AiPathPointsRemaining.Enqueue(aiPathPoint);
        }

        // Are we there yet?
        var arrival = MathF.Max(Owner.Owner.Template.Scale, PathFollowRules.PatrolWaypointArrivalMetres);
        if (TargetPosition != Vector3.Zero && HasArrived(Owner.Owner.Transform.World.Position, TargetPosition, arrival))
        {
            TargetPosition = Vector3.Zero;
        }

        // No current target? Set it!
        if (TargetPosition == Vector3.Zero && AiPathPointsRemaining.TryDequeue(out var nextPos))
        {
            switch (nextPos.Action)
            {
                case AiPathPointAction.None:
                    break;
                case AiPathPointAction.DisableLoop:
                    AiPathLooping = false;
                    break;
                case AiPathPointAction.EnableLoop:
                    AiPathLooping = true;
                    break;
                case AiPathPointAction.Speed:
                    if (float.TryParse(nextPos.Param, CultureInfo.InvariantCulture, out var newSpeed))
                        AiPathSpeed = newSpeed;
                    break;
                case AiPathPointAction.ActorFlags:
                    if (byte.TryParse(nextPos.Param, out var newStance))
                        AiPathActorFlags = newStance;
                    break;
                case AiPathPointAction.ReturnToCommandSet:
                    Owner.GoToRunCommandSet();
                    return true;
                case AiPathPointAction.Despawn:
                    RemoveOwner(Owner.Owner);
                    return true;
                default:
                    throw new NotSupportedException($"Not supported nextPos.Action value: {nextPos.Action}");
            }

            // Set next move point if it's not zero
            if (!nextPos.Position.Equals(Vector3.Zero))
            {
                TargetPosition = AiUtils.SnapPathPoint(Owner, nextPos.Position);
                Owner.Owner.ResetWalkerProgress();
            }
        }

        // We know where to go? Then go that direction
        if (TargetPosition != Vector3.Zero)
        {
            if (Owner.Owner.IsWalkerStuck())
            {
                Owner.Owner.StopMovement();
                Owner.Owner.ResetWalkerProgress();
                TargetPosition = Vector3.Zero;
                return HasUnhandledPathMovementData();
            }

            var moveSpeed = (double)PathFollowRules.LegMetresPerSecond(Owner, AiPathSpeed);
            moveSpeed *= Math.Min(delta.TotalSeconds, 1.0);
            Owner.Owner.MoveTowards(TargetPosition, (float)moveSpeed, AiPathActorFlags);

            // Move the idle "home" location along with the path, so it doesn't immediately trigger a return to home state when going into combat
            Owner.IdlePosition = Owner.Owner.Transform.World.Position;
        }

        return HasUnhandledPathMovementData();
    }

    /// <summary>
    /// Takes an NPC out of the world, a new one comes to its place after the usual time
    /// </summary>
    public static void RemoveOwner(Npc npc)
    {
        npc.Buffs.RemoveAllEffects();
        if (npc.Spawner == null)
        {
            npc.Delete();
            return;
        }

        // The first call takes the NPC off the list of its spawner, a new one never came without it
        npc.DoDespawn(npc);
        npc.Spawner.DespawnWithRespawn(npc);
    }

    public bool HasUnhandledPathMovementData()
    {
        return AiPathPointsRemaining.Count > 0 || AiPathLooping || TargetPosition != Vector3.Zero;
    }

    public bool HasPathMovementData()
    {
        return AiPathPointsRemaining.Count > 0 || (AiPathLooping && AiPathPoints.Count > 0);
    }

}
