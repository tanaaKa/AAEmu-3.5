using System.Numerics;

using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.AI.Utils;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.SkillControllers;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Models.Game.Units.Static;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.AI.v2.Behaviors.Common;

public class ReturnStateBehavior : BaseCombatBehavior
{
    private DateTime _timeoutTime;
    private bool _enter;
    private int _returnPlanAttempts;
    /// <summary>Straight run home ended short; wait for <see cref="ReturnMovementRules.ReturnTimeoutMs"/> (Zones <c>EndShortOfHome</c>).</summary>
    private bool _returnStoppedShort;
    private Vector3 _progressFrom;
    private DateTime _progressAt;

    private static bool Fixes => AppConfiguration.Instance.World.NpcReturnFixes;

    public override void Enter()
    {
        // TODO : Autodisable
        Ai.Owner.ResetWalkerProgress();
        if (NpcGroupFormation.TryGetFormationPoint(Ai.Owner, out var formationPoint))
            Ai.IdlePosition = formationPoint;
        Ai.CombatApproachMoving = false;

        if (!Ai.Owner.AggroTable.IsEmpty)
            Ai.Owner.ClearAllAggro();

        Ai.Owner.SetTarget(null);
        // TODO: Ai.Owner.DisableAggro();

        Ai.Owner.IsInBattle = false;
        Ai.Owner.CurrentGameStance = GameStanceType.Relaxed;
        Ai.Owner.CurrentAlertness = MoveTypeAlertness.Idle;
        Ai.Owner.BroadcastPacket(new SCUnitModelPostureChangedPacket(Ai.Owner, Ai.Owner.AnimActionId, false), false);

        // Ai.AiPathPointsRemaining.Clear(); // Remove whatever path we're on
        // Ai.Owner.Simulation.TargetPosition = Vector3.Zero; // And reset expected target

        //var needRestorationOnReturn = true; // TODO: Use params & alertness values
        //if (needRestorationOnReturn)
        // StartSkill RETURN SKILL TYPE
        Ai.Owner.Buffs.AddBuff((uint)BuffConstants.NpcReturn, Ai.Owner);
        if (Ai.Param == null || Ai.Param.RestorationOnReturn)
        {
            var oldHp = Ai.Owner.Hp;
            if (!Ai.Owner.RestoreHp(Ai.Owner.MaxHp))
                return;

            Ai.Owner.PostUpdateCurrentHp(Ai.Owner, oldHp, Ai.Owner.Hp, KillReason.Unknown);
            Ai.Owner.Mp = Ai.Owner.MaxMp;
            Ai.Owner.BroadcastPacket(new SCUnitPointsPacket(Ai.Owner.ObjId, Ai.Owner.Hp, Ai.Owner.Mp, Ai.Owner.HighAbilityRsc), true);
        }

        //var alwaysTeleportOnReturn = false; // TODO: get from params
        //if (alwaysTeleportOnReturn)
        if (Ai.Param is { AlwaysTeleportOnReturn: true })
        {
            OnCompletedReturn();
            return;
        }

        //var goReturnState = true; // TODO: get from params
        //if (!goReturnState)
        if (Ai.Param is { GoReturnState: false })
        {
            OnCompletedReturnNoTeleport();
            return;
        }

        var home = AiUtils.SnapPathPoint(Ai, Ai.HomePosition);
        if (ReturnMovementRules.ReturnStopsShort
            && MathUtil.CalculateDistance(home, Ai.Owner.Transform.World.Position, true) <= ReturnMovementRules.HomeRadiusMetres)
        {
            OnCompletedReturnNoTeleport();
            return;
        }

        _returnStoppedShort = false;
        if (!TryPlanReturnRoute()
            && PathPlanningRules.UseNavPathPlanner
            && !ReturnMovementRules.ReturnWithoutRouteEnabled)
        {
            OnCompletedReturn();
            return;
        }

        if (!Ai.Owner.ReturningOnPlannedRoute && ReturnMovementRules.ReturnWithoutRouteEnabled)
            _returnStoppedShort = true;

        _timeoutTime = DateTime.UtcNow.AddMilliseconds(ReturnMovementRules.ReturnTimeoutMs);
        _progressFrom = Ai.Owner.Transform.World.Position;
        _progressAt = DateTime.UtcNow;
        _enter = true;
    }

    public override void Tick(TimeSpan delta)
    {
        if (!_enter)
            return; // not initialized yet Enter()

        // It cannot hate anybody on the way, a fight would end in the same pass and the way home start again
        if (!Fixes && ReturnMovementRules.ReturnKeepsNewHostiles && CheckAggression())
            return;

        if (Fixes && IsHeldUp())
        {
            OnCompletedReturn();
            return;
        }

        if (Ai.Owner.IsWalkerStuck())
        {
            Ai.Owner.StopMovement();
            Ai.Owner.ResetWalkerProgress();
            if (Ai.Owner.ReturningOnPlannedRoute && Ai.PathNode is { FoundPath.Count: > 0 })
            {
                Ai.PathNode.FoundPath.Dequeue();
                if (Ai.PathNode.FoundPath.Count == 0)
                    Ai.Owner.ReturningOnPlannedRoute = false;
            }
            else if (Ai.Owner.ReturningOnPlannedRoute)
            {
                Ai.Owner.ReturningOnPlannedRoute = false;
                Ai.PathNode?.FoundPath.Clear();
            }
            else
                _returnStoppedShort = true;

            return;
        }

        if (!_returnStoppedShort
            && !Ai.Owner.ReturningOnPlannedRoute
            && PathPlanningRules.UseNavPathPlanner
            && _returnPlanAttempts < ReturnMovementRules.ReturnPlanRetries)
            TryPlanReturnRoute();

        var moveSpeed = Ai.GetRealMovementSpeed(Ai.Owner.BaseMoveSpeed);
        var moveFlags = Ai.GetRealMovementFlags(moveSpeed);
        moveSpeed *= StepSeconds(delta);
        var home = AiUtils.SnapPathPoint(Ai, Ai.HomePosition);
        if (!Ai.Owner.ReturningOnPlannedRoute)
            home = ReturnStraightRules.ClipStraightReturn(Ai, Ai.Owner.Transform.World.Position, home);
        var stopRadius = ReturnMovementRules.ReturnStopsShort
            ? ReturnMovementRules.HomeRadiusMetres
            : 0.5f;

        var distanceToHome = MathUtil.CalculateDistance(home, Ai.Owner.Transform.World.Position, true);
        if (distanceToHome <= stopRadius)
        {
            // The straight way can end at a slope far from home
            if (Fixes && MathUtil.CalculateDistance(Ai.HomePosition, Ai.Owner.Transform.World.Position) > stopRadius)
                OnCompletedReturn();
            else
                OnCompletedReturnNoTeleport();
            return;
        }

        if (Ai.Owner.ReturningOnPlannedRoute && Ai.PathNode is { FoundPath.Count: > 0 })
        {
            var next = AiUtils.SnapPathPoint(Ai, Ai.PathNode.FoundPath.Peek());
            // The height of a corner can be some metres off on a slope, so it counts as reached without it
            var distToNext = MathUtil.CalculateDistance(Ai.Owner.Transform.World.Position, next, !Fixes);
            if (distToNext < ReturnMovementRules.ReturnWaypointArrivalMetres)
            {
                Ai.PathNode.FoundPath.Dequeue();
                if (Ai.PathNode.FoundPath.Count > 0)
                    next = AiUtils.SnapPathPoint(Ai, Ai.PathNode.FoundPath.Peek());
                else
                    next = home;
            }

            if (Fixes && !Ai.Owner.CanFly && ReturnMovementRules.IsOnOtherLevel(Ai.Owner.Transform.World.Position, next))
            {
                OnCompletedReturn();
                return;
            }

            // The usual tolerance is wider than the distance at which a corner counts as reached
            Ai.Owner.MoveTowards(next, (float)moveSpeed, moveFlags, Fixes ? CombatChaseRules.CornerToleranceMetres : 1f);
        }
        else
            Ai.Owner.MoveTowards(home, (float)moveSpeed, moveFlags);

        if (DateTime.UtcNow > _timeoutTime)
            OnCompletedReturn();
    }

    /// <summary>
    /// Whether it has stood in one place for too long. A knock-back or a lift moves it by itself and does not count.
    /// </summary>
    private bool IsHeldUp()
    {
        var now = DateTime.UtcNow;
        var position = Ai.Owner.Transform.World.Position;
        if (Ai.Owner.ActiveSkillController is { State: SkillController.SCState.Running } ||
            Vector3.Distance(position, _progressFrom) >= ReturnMovementRules.HeldUpMetres)
        {
            _progressFrom = position;
            _progressAt = now;
            return false;
        }

        return (now - _progressAt).TotalMilliseconds >= ReturnMovementRules.HeldUpMs;
    }

    private bool TryPlanReturnRoute()
    {
        Ai.Owner.ReturningOnPlannedRoute = false;
        Ai.PathNode?.FoundPath.Clear();

        if (!PathPlanningRules.UseNavPathPlanner || Ai.Owner.ParentWorld is not { } world || Ai.PathNode == null)
            return false;

        var from = Ai.Owner.Transform.World.Position;
        var home = AiUtils.SnapPathPoint(Ai, Ai.HomePosition);
        Ai.PathNode.ZoneKey = Ai.Owner.ParentWorld?.Template is { } tpl
            ? WorldManager.Instance.GetZoneId(tpl, from.X, from.Y)
            : Ai.Owner.Transform.ZoneId;
        var path = Ai.PathNode.FindPath(world, from, home);
        if (path.Count < 2)
        {
            _returnPlanAttempts++;
            return false;
        }

        _returnPlanAttempts = 0;
        _returnStoppedShort = false;
        Ai.Owner.ReturningOnPlannedRoute = true;
        Ai.PathNode.FoundPath = AiUtils.BuildPathQueue(Ai, world, path, home);
        if (Ai.PathNode.FoundPath.TryPeek(out var first)
            && MathUtil.CalculateDistance(from, first, true) < 0.5f)
            Ai.PathNode.FoundPath.Dequeue();
        return true;
    }

    private void OnCompletedReturn()
    {
        var destination = Ai.HomePosition;
        if (!ReturnMovementRules.TeleportHomeHeightEnabled && !Ai.Owner.CanFly)
            destination = destination with { Z = Ai.Owner.Transform.World.Position.Z };

        if (ReturnMovementRules.TeleportEndsWalkEnabled)
        {
            Ai.Owner.IsInPatrol = false;
            Ai.Owner.ReturningOnPlannedRoute = false;
        }

        var distanceHome = MathUtil.CalculateDistance(destination, Ai.Owner.Transform.World.Position, true);
        if (distanceHome > ReturnMovementRules.HomeRadiusMetres)
        {
            if (Fixes)
            {
                // A step of any length ends at the first wall
                Ai.Owner.PutAt(destination);
            }
            else
            {
                Ai.Owner.MoveTowards(destination, 1000000.0f);
                Ai.Owner.StopMovement();
            }
        }
        else if (ReturnMovementRules.TeleportEndsWalkEnabled)
            Ai.Owner.StopMovement();

        OnCompletedReturnNoTeleport();
    }

    public void OnCompletedReturnNoTeleport()
    {
        var here = AiUtils.SnapWalkTarget(Ai, Ai.Owner.Transform.World.Position);
        var flatHome = MathUtil.CalculateDistance(
            new Vector3(Ai.HomePosition.X, Ai.HomePosition.Y, here.Z), here, true);
        // The height it arrived with may be that of the terrain below the floor and must not become its home
        if (flatHome <= ReturnMovementRules.HomeRadiusMetres * 2f && !Ai.Owner.SettleAtHome())
        {
            Ai.HomePosition = Ai.HomePosition with { Z = here.Z };
            Ai.IdlePosition = here;
        }

        if (ReturnMovementRules.ReturnKeepsNewHostiles && !Ai.Owner.AggroTable.IsEmpty)
        {
            var top = Ai.Owner.AggroTable.Values
                .OrderByDescending(o => o.TotalAggro)
                .Select(o => o.Owner)
                .FirstOrDefault(o => o is Unit { Hp: > 0, IsDead: false });
            if (top is Unit reserved)
            {
                Ai.Owner.SetTarget(reserved);
                Ai.GoToCombat();
                return;
            }

            Ai.Owner.ClearAllAggro();
        }

        if (Ai.PathHandler.HasPathMovementData() && PathWalkerRules.ShouldEnterFollowPath(Ai.Owner))
        {
            Ai.GoToDefaultBehavior();
            return;
        }

        Ai.GoToIdle();
    }

    public override void Exit()
    {
        // TODO: Ai.Owner.EnableAggro();
        Ai.Owner.ReturningOnPlannedRoute = false;
        Ai.PathNode?.FoundPath.Clear();
        Ai.Owner.BroadcastPacket(new SCUnitModelPostureChangedPacket(Ai.Owner, Ai.Owner.AnimActionId, true), false);
        Ai.Owner.Buffs.RemoveBuff((uint)BuffConstants.NpcReturn);
        _returnStoppedShort = false;
        _enter = false;
    }
}