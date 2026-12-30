using System.Numerics;

using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.Skills.SkillControllers;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.NPChar;

public partial class Npc
{
    /// <summary>The speed every NPC was said to run at, in millimeters per second</summary>
    private const float UsualToldSpeed = 4000f;

    /// <summary>Anything faster than this is no walk, in millimeters per second</summary>
    private const float FastestToldSpeed = 20000f;

    /// <summary>How far an NPC turns before the clients are told, in 128ths of a full turn</summary>
    private const int TurnTolerance = 3;

    /// <summary>How long after its last step a walking NPC is known to stand</summary>
    private static readonly TimeSpan s_missingStepTime = TimeSpan.FromMilliseconds(250);

    private DateTime? _toldStepAt;

    /// <summary>The time the current pass of the AI makes up for, 0 outside of one</summary>
    internal float PassSeconds { get; set; }

    /// <summary>
    /// The speed told to the clients, which move the NPC on by themselves between two steps
    /// </summary>
    private float ToldSpeed(float step, bool blockedByWall)
    {
        var usual = MovementAnimSpeedQuant(step, blockedByWall);
        return AppConfiguration.Instance.World.NpcMovePacketFixes ? RealSpeed(step, PassSeconds, usual) : usual;
    }

    /// <param name="step">Length of the step in meters</param>
    /// <param name="seconds">The time the step took, 0 when it is not known</param>
    /// <param name="usual">What is told when the real speed is not known</param>
    /// <returns>Millimeters per second</returns>
    internal static float RealSpeed(float step, float seconds, float usual)
    {
        if (usual <= 0f || seconds <= 0f)
            return usual;

        var speed = step / seconds * 1000f;
        return speed > FastestToldSpeed ? UsualToldSpeed : speed;
    }

    /// <summary>
    /// What an NPC that does not move stands on. Without solid ground the client shows it hanging in the air.
    /// </summary>
    internal static MoveTypeActorFlags StandingFlags(GameStanceType stance) =>
        AppConfiguration.Instance.World.NpcMovePacketFixes &&
        stance is not (GameStanceType.Fly or GameStanceType.Swim or GameStanceType.CoSwim)
            ? MoveTypeActorFlags.StandingOnSolid
            : MoveTypeActorFlags.None;

    private static bool IsSameStop(
        (Vector3 Position, sbyte Rotation, MoveTypeFlags Flags, GameStanceType Stance, MoveTypeAlertness Alertness) now,
        (Vector3 Position, sbyte Rotation, MoveTypeFlags Flags, GameStanceType Stance, MoveTypeAlertness Alertness) told)
    {
        if (AppConfiguration.Instance.World.NpcMovePacketFixes && TurnBetween(now.Rotation, told.Rotation) <= TurnTolerance)
            now.Rotation = told.Rotation;
        return now == told;
    }

    internal static int TurnBetween(sbyte a, sbyte b)
    {
        var difference = Math.Abs(a - b) % 128;
        return Math.Min(difference, 128 - difference);
    }

    /// <summary>
    /// Turns a standing NPC towards a point. The clients are only told when it really turns.
    /// </summary>
    public void FaceTowards(Vector3 point)
    {
        if (!AppConfiguration.Instance.World.NpcMovePacketFixes)
        {
            LookTowards(point);
            return;
        }

        // A leap or a lift turns it by itself
        if (ActiveSkillController is { State: SkillController.SCState.Running })
            return;

        if (Vector2.DistanceSquared(new Vector2(point.X, point.Y), new Vector2(Transform.Local.Position.X, Transform.Local.Position.Y)) > 0.0001f)
            Transform.Local.SetRotationDegree(0f, 0f, (float)MathUtil.CalculateAngleFrom(Transform.Local.Position, point) - 90);
        StopMovement();
    }

    /// <summary>
    /// Tells the clients that an NPC stands which they still see walking, because a root, a stun or a skill holds it
    /// </summary>
    internal void StopWhenHeld()
    {
        if (_toldStepAt is not { } told || DateTime.UtcNow - told < s_missingStepTime ||
            !AppConfiguration.Instance.World.NpcMovePacketFixes)
            return;

        // The controller tells its own movement
        _toldStepAt = null;
        if (ActiveSkillController is not { State: SkillController.SCState.Running })
            StopMovement(true);
    }

    /// <summary>
    /// Puts an NPC to a place at once, whatever stands in between
    /// </summary>
    internal void PutAt(Vector3 position)
    {
        var from = Transform.Local.ClonePosition();
        Transform.Local.SetPosition(position.X, position.Y, position.Z);
        ResetWalkerProgress();
        CheckMovedPosition(from);
        StopMovement(true);
    }
}
