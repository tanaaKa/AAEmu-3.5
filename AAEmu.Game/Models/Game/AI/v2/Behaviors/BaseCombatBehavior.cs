using System.Diagnostics;
using System.Numerics;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.AI.Utils;
using AAEmu.Game.Models.Game.AI.v2.Framework;
using AAEmu.Game.Models.Game.AI.v2.Params;
using AAEmu.Game.Models.Game.AI.v2.Params.Almighty;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.SkillControllers;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.StaticValues;

using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.AI.v2.Behaviors;

public abstract class BaseCombatBehavior : Behavior
{
    protected bool _strafeDuringDelay;
    protected string _pipeName;
    protected uint _phaseType;
    protected DateTime _combatStartTime;
    protected Queue<AiSkill> _skillQueue;
    private bool _startingSkillAlreadyUsed;

    /// <summary>A route search that takes longer than this is worth a line in the log</summary>
    private static readonly TimeSpan s_slowPathSearch = TimeSpan.FromMilliseconds(50);

    [ThreadStatic]
    private static List<(int Aggro, Unit Owner)> s_abusers;

    public void MoveInRange(BaseUnit target, TimeSpan delta)
    {
        if (Ai?.Owner == null)
            return;

        if (Ai.Owner.DisplacedUntil.HasValue && Ai.Owner.DisplacedUntil.Value > DateTime.UtcNow)
            return;

        if (Ai.Owner.Buffs.HasEffectsMatchingCondition(e =>
                e.Template.Stun
                || e.Template.Sleep
                || e.Template.Root
                || e.Template.KnockDown
                || e.Template.Fastened)
            || Ai.Owner.IsDead)
        {
            return;
        }

        // Combat chase runs BEFORE Npc.MoveTowards in the AI tick. A plain Shackle
        // check here would hard-root the NPC for every slow that rides the Shackle
        // tag (e.g. Charged Bolt — Shackle + DecreaseMoveSpeed), turning a slow
        // into a full root during combat. Exclude buffs that also carry the
        // DecreaseMoveSpeed tag so they slow rather than stop, matching the gate
        // in Npc.MoveTowards. The Snare-only check is kept alongside.
        if (Ai.Owner.Buffs.CheckBuffsExcludingTags(
                SkillManager.Instance.GetBuffsByTagId((uint)SkillConstants.Shackle),
                [(uint)SkillConstants.DecreaseMoveSpeed]) ||
            Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)SkillConstants.Snare)))
        {
            return;
        }

        if ((Ai.Owner.ActiveSkillController?.State ?? SkillController.SCState.Ended) == SkillController.SCState.Running)
            return;

        var speed = Ai.GetRealMovementSpeed(Ai.Owner.BaseMoveSpeed);
        var moveFlags = Ai.GetRealMovementFlags(speed);
        speed *= StepSeconds(delta);

        // Fish overrides
        if (Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)TagsEnum.Fish)))
        {
            // Sports fish movement logic
            // Halve the speed for the sports fish movement logic
            speed *= 0.5;

            // Buff 1021: Move left (i.e. as far left as possible)
            if (Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)TagsEnum.Left)))
            {
                var currentPosition = Ai.Owner.Transform.World.Position;
                // Define a target far to the left 
                var leftTarget = new Vector3(currentPosition.X - 10000, currentPosition.Y, currentPosition.Z);
                Ai.Owner.LookTowards(leftTarget);
                Ai.Owner.MoveTowards(leftTarget, (float)speed, moveFlags);
                return;
            }

            // Buff 1020: Move right
            if (Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)TagsEnum.Right)))
            {
                var currentPosition = Ai.Owner.Transform.World.Position;
                var rightTarget = new Vector3(currentPosition.X + 10000, currentPosition.Y, currentPosition.Z);
                Ai.Owner.LookTowards(rightTarget);
                Ai.Owner.MoveTowards(rightTarget, (float)speed, moveFlags);
                return;
            }

            // Buff 1023: Run away from the player's location (i.e. the target)
            if (Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)TagsEnum.Back)))
            {
                var currentPosition = Ai.Owner.Transform.World.Position;
                var playerPosition = target.Transform.World.Position;
                // Calculate the opposite direction from the player
                var runDirection = currentPosition - playerPosition;
                if (runDirection.Length() == 0)
                {
                    // Fallback in case we're exactly on top of the player: default to right
                    runDirection = new Vector3(1, 0, 0);
                }
                runDirection = Vector3.Normalize(runDirection);
                // Create a target far away in that direction
                var runTarget = currentPosition + runDirection * 10000;
                Ai.Owner.LookTowards(runTarget);
                Ai.Owner.MoveTowards(runTarget, (float)speed, moveFlags);
                return;
            }

            // Buff 1022: Descend (move downward)
            if (Ai.Owner.Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)TagsEnum.Descend)))
            {
                var currentPosition = Ai.Owner.Transform.World.Position;
                var descendTarget = new Vector3(currentPosition.X, currentPosition.Y - 10000, currentPosition.Z);
                Ai.Owner.LookTowards(descendTarget);
                Ai.Owner.MoveTowards(descendTarget, (float)speed, moveFlags);
                return;
            }

            // If no specific fish buff is active, remain still.
            Ai.Owner.StopMovement();
            return;
        }

        var range = Ai.Owner.Template.AttackStartRangeScale;
        if (Ai.Owner.Template.UseRangeMod)
        {
            if (_maxWeaponRange != 0)
                range *= _maxWeaponRange;
        }

        if (Ai.Owner.Template.BaseSkillId == 2 && Ai.Owner.Template.Skills.Count == 0 && range == 4)
        {
            range -= 1f; // Fix that ID=7927, Plateau Earth Elemental can hit with a melee attack
        }

        if (Ai.Owner.FightDistance > 0)
            range = Ai.Owner.FightDistance;

        var distanceToTarget = Ai.Owner.GetDistanceTo(target, true);
        var chaseStart = CombatChaseRules.ChaseStartRange(range, Ai.CombatApproachMoving);
        var chaseStop = CombatChaseRules.ChaseStopRange(range);
        // Whoever is hidden behind a floor or a wall has to be reached first
        if (target != null && !NpcSightRules.SeesEnemy(Ai, target))
        {
            chaseStart = Math.Min(chaseStart, 1f);
            chaseStop = Math.Min(chaseStop, 0.5f);
        }


        if (Ai.Owner.IsWalkerStuck())
        {
            Ai.Owner.StopMovement();
            Ai.CombatApproachMoving = false;
            Ai.Owner.ResetWalkerProgress();
            if (Ai.PathNode is { FoundPath.Count: > 0 })
                Ai.PathNode.FoundPath.Dequeue();
        }

        var chaseGoal = AiUtils.SnapWalkTarget(Ai, target.Transform.World.Position);

        void StopChaseAndFace()
        {
            if (!AppConfiguration.Instance.World.NpcMovePacketFixes)
                Ai.Owner.StopMovement();
            Ai.CombatApproachMoving = false;
            Ai.Owner.FaceTowards(target.Transform.World.Position);
        }

        void PlanChaseIfNeeded()
        {
            if (!CombatChaseRules.ShouldReplanPath(Ai.CombatApproachMoving, Ai.LastChasePlanUtc, Ai.LastChasePlanTarget, chaseGoal))
                return;
            var stopWatch = Stopwatch.StartNew();
            Ai.Owner.FindPath((Unit)target);
            stopWatch.Stop();
            if (stopWatch.Elapsed >= s_slowPathSearch)
                Logger.Warn($"FindPath took {stopWatch.Elapsed} for Ai.Owner.ObjId:{Ai.Owner.ObjId}, Owner.TemplateId {Ai.Owner.TemplateId} @ {Ai.Owner.Transform}");
            Ai.LastChasePlanUtc = DateTime.UtcNow;
            Ai.LastChasePlanTarget = chaseGoal;
        }

        if (PathPlanningRules.UseNavPathPlanner && target != null)
        {
            if (Ai.PathNode != null)
                PlanChaseIfNeeded();

            if (Ai.PathNode is { FoundPath.Count: > 0 } && !Ai.PathNode.FoundPath.Peek().Equals(Vector3.Zero))
            {
                var nextPathPoint = AiUtils.SnapPathPoint(Ai, Ai.PathNode.FoundPath.Peek());
                // The height of a corner can be some metres off on a slope, so it counts as reached without it
                var distToWaypoint = MathUtil.CalculateDistance(Ai.Owner.Transform.World.Position, nextPathPoint, !Ai.PathNode.RouteHasCorners);
                if (distToWaypoint < CombatChaseRules.ChaseWaypointArrivalMetres)
                {
                    Ai.PathNode.FoundPath.Dequeue();
                    if (Ai.PathNode.FoundPath.TryPeek(out var peek) && !peek.Equals(Vector3.Zero))
                        nextPathPoint = AiUtils.SnapPathPoint(Ai, peek);
                }

                if (Ai.PathNode.RouteHasCorners)
                {
                    Ai.Owner.SqueezePastWall();
                    // Only the target is met at weapon range, a corner has to be reached before the next one is due
                    if (Ai.PathNode.FoundPath.Count > 1)
                    {
                        Ai.Owner.MoveTowards(nextPathPoint, (float)speed, moveFlags, CombatChaseRules.CornerToleranceMetres);
                        Ai.CombatApproachMoving = true;
                        return;
                    }
                }

                distanceToTarget = MathUtil.CalculateDistance(Ai.Owner.Transform.World.Position, nextPathPoint, true);
                if (distanceToTarget > chaseStart)
                {
                    Ai.Owner.MoveTowards(nextPathPoint, (float)speed, moveFlags, chaseStop);
                    Ai.CombatApproachMoving = true;
                }
                else if (Ai.PathNode.FoundPath.Count <= 1)
                {
                    // The last point may be gone already
                    Ai.PathNode.FoundPath.Clear();
                    StopChaseAndFace();
                }
                else
                {
                    Ai.PathNode.CurrentTargetPos = AiUtils.SnapPathPoint(Ai, Ai.PathNode.FoundPath.Dequeue());
                }
            }
            else
            {
                if (distanceToTarget > chaseStart)
                {
                    Ai.Owner.MoveTowards(chaseGoal, (float)speed, moveFlags, chaseStop);
                    Ai.CombatApproachMoving = true;
                }
                else
                    StopChaseAndFace();
            }
        }
        else
        {
            if (distanceToTarget > chaseStart && target != null)
            {
                Ai.Owner.MoveTowards(chaseGoal, (float)speed, moveFlags, chaseStop);
                Ai.CombatApproachMoving = true;
            }
            else
                StopChaseAndFace();
        }
    }

    protected bool CanStrafe
    {
        get
        {
            return DateTime.UtcNow > _delayEnd || _strafeDuringDelay;
        }
    }

    protected bool IsUsingSkill
    {
        get
        {
            return Ai.Owner.SkillTask != null || Ai.Owner.ActivePlotState != null;
        }
    }

    protected bool CanUseSkill
    {
        get
        {
            if (IsUsingSkill || Ai.Owner.HasLengthyEffects)
                return false;
            if ((Ai.Owner?.ActiveSkillController?.State ?? SkillController.SCState.Ended) == SkillController.SCState.Running)
                return false;
            if (Ai.Owner != null && Ai.Owner.Buffs.HasEffectsMatchingCondition(e => e.Template.Stun || e.Template.Sleep || e.Template.Silence))
                return false;
            return Ai.Owner != null && DateTime.UtcNow >= _delayEnd && !Ai.Owner.IsGlobalCooldownDone;
        }
    }

    // TODO: Absolute return dist
    protected bool ShouldReturn
    {
        get
        {
            // Never trigger return while a SkillController (Fear, Lift, Pull, Dash, Leap)
            // is actively driving the NPC. The SC owns movement until the buff expires;
            // a return decision here would tear it out mid-flight and teleport home.
            if ((Ai.Owner.ActiveSkillController?.State ?? SkillController.SCState.Ended) == SkillController.SCState.Running)
                return false;

            var returnDistance = 50f;

            if (Ai.Owner.Template.ReturnDistance > 0)
            {
                returnDistance = Ai.Owner.Template.ReturnDistance;
            }

            if (Ai.Owner.HuntDistance > 0)
                returnDistance = Ai.Owner.HuntDistance;

            if (Ai.Owner.CurrentTarget == null)
                return true; // no target, returning

            var distanceToTarget = MathUtil.CalculateDistance(Ai.Owner.Transform.World.Position, Ai.Owner.CurrentTarget.Transform.World.Position, true);
            var distanceToIdlePosition = MathUtil.CalculateDistance(Ai.Owner.Transform.World.Position, Ai.IdlePosition, true);

            // Beyond the absolute distance it returns as well: the return state teleports it home when walking takes too long.
            // It used to keep fighting there for ever, anywhere in the world.
            return distanceToTarget > returnDistance || distanceToIdlePosition > returnDistance;
        }
    }

    /// <summary>
    /// Updates Aggro target to the one with the most aggro
    /// </summary>
    /// <returns></returns>
    public bool UpdateTarget()
    {
        // Check if owner still exists
        if (Ai?.Owner == null)
        {
            return false;
        }

        // Don't update / change target while a SkillController is running (Fear, Lift).
        // SetTarget below would broadcast SCTargetChangedPacket, which the 1.2 client
        // turns into a "look at target" facing overlay — so a fear'd NPC visually keeps
        // looking straight at the player even while running away from them.
        if ((Ai.Owner.ActiveSkillController?.State ?? SkillController.SCState.Ended) == SkillController.SCState.Running)
            return Ai.Owner.CurrentTarget != null;

        if (Ai.Owner.TryFocusTaunt())
            return true;

        foreach (var (_, abuser) in AbusersByAggro())
        {
            //Ai.Owner.LookTowards(abuser.Transform.World.Position); // Prevents archers from escaping (they spin around all the time)

            if (PathPlanningRules.UseNavPathPlanner)
            {
                if (Ai.Owner.UnitIsVisible(abuser) && !abuser.IsDead)
                {
                    if (Ai.Owner.CurrentAggroTarget != abuser && !Ai.AlreadyTargeted)
                    {
                        var goal = AiUtils.SnapWalkTarget(Ai, abuser.Transform.World.Position);
                        if (CombatChaseRules.ShouldReplanPath(Ai.CombatApproachMoving, Ai.LastChasePlanUtc, Ai.LastChasePlanTarget, goal))
                        {
                            Ai.Owner.FindPath(abuser);
                            Ai.LastChasePlanUtc = DateTime.UtcNow;
                            Ai.LastChasePlanTarget = goal;
                        }
                    }
                    Ai.Owner.CurrentAggroTarget = abuser;
                    Ai.Owner.SetTarget(abuser);
                    UpdateAggroHelp(abuser);
                    return true;
                }
            }
            else
            {
                if (Ai.Owner.UnitIsVisible(abuser) && !abuser.IsDead)
                {
                    // check that such a Npc is in the database, there are cases that it is in the game, but not in the database
                    var currentTarget = abuser.ObjId > 0 ? Ai.Owner.ParentWorld.GetUnit(abuser.ObjId) : null;
                    if (currentTarget == null)
                        continue;

                    Ai.Owner.CurrentAggroTarget = abuser;
                    Ai.Owner.SetTarget(abuser);
                    UpdateAggroHelp(abuser);
                    return true;
                }
            }
            Ai.Owner.ClearAggroOfUnit(abuser);
        }

        // Only remove CurrentTarget is either no unit selected, or if target is already dead
        if (Ai.Owner.CurrentTarget is not Unit currentTargetUnit)
        {
            Ai.Owner.CurrentAggroTarget = null;
            Ai.Owner.SetTarget(null);
        }
        else if (currentTargetUnit.Hp <= 0 || currentTargetUnit.IsDead)
        {
            Ai.Owner.CurrentAggroTarget = null;
            Ai.Owner.SetTarget(null);
        }

        return false;
    }

    /// <summary>
    /// Who has aggro on the NPC, the one with the most first. The list is used again by the next call on the same thread.
    /// </summary>
    private List<(int Aggro, Unit Owner)> AbusersByAggro()
    {
        var abusers = s_abusers ??= [];
        abusers.Clear();
        foreach (var (_, aggro) in Ai.Owner.AggroTable)
            abusers.Add((aggro.TotalAggro, aggro.Owner));
        if (abusers.Count > 1)
            abusers.Sort(static (a, b) => b.Aggro.CompareTo(a.Aggro));

        return abusers;
    }

    protected void CheckPipeName()
    {
        if (_pipeName == "phase_dragon_ground" || _phaseType == 1) // "PHASE_DRAGON_GROUND = 1;"
        {
            // try to find Z first in GeoData, and then in HeightMaps, if not found, leave Z as it is
            var pos = Ai.Owner.Transform.Local.Position;
            Ai.Owner.Transform.Local.SetHeight(Ai.Owner.ResolveWalkHeight(pos.X, pos.Y));
        }
        else if (_pipeName == "phase_dragon_fly_hovering" || _phaseType == 2) // "PHASE_DRAGON_HOVERING = 2;"
        {
            Ai.Owner.Transform.Local.SetHeight(Ai.Owner.Transform.Local.Position.Z + 15f);
            Ai.Owner.StopMovement();
        }
        else if (_pipeName == "phase_dragon_fly_path" && Ai.Owner.HuntDistance <= 0) // a hunter has no route to go back to
        {
            Ai.GoToFollowPath();
        }
    }

    protected bool RefreshSkillQueue(List<AiSkillList> skillLists, AiParams aiParams)
    {
        var targetDist = Ai.Owner.GetDistanceTo(Ai.Owner.CurrentTarget);
        var aiSkillLists = RequestAvailableAiSkillList(skillLists);
        // While every skill of a list cools down the monster takes another list or its basic attack.
        // A list that starts a phase counts even without a skill.
        aiSkillLists.RemoveAll(list => string.IsNullOrEmpty(list.PipeName) && list.PhaseType == 0 && !HasReadySkill(list, targetDist));
        if (aiSkillLists.Count > 0)
        {
            // select a set of skills by dice
            var selectedSkillList = aiSkillLists.RandomElementByWeight(s => s.Dice);
            if (selectedSkillList != null)
            {
                _pipeName = selectedSkillList.PipeName;
                _phaseType = selectedSkillList.PhaseType;
                aiParams.RestorationOnReturn = selectedSkillList.Restoration;
                aiParams.GoReturnState = selectedSkillList.GoReturn;

                if (Logger.IsTraceEnabled)
                    Logger.Trace($"RefreshSkillQueue: Dice Check: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, healthRange=[{selectedSkillList.HealthRangeMin}.{selectedSkillList.HealthRangeMax}], timeElapsed={(DateTime.UtcNow - _combatStartTime).TotalSeconds}, timeRange=[{selectedSkillList.TimeRangeStart}.{selectedSkillList.TimeRangeEnd}], skills Count={selectedSkillList.SkillLists.Count}, Dice={selectedSkillList.Dice}");

                // add startAiSkill first to the queue if it is available
                if (selectedSkillList.StartAiSkills.Count > 0 && !_startingSkillAlreadyUsed)
                {
                    foreach (var skill in selectedSkillList.StartAiSkills)
                    {
                        if (Ai.Owner.Cooldowns.CheckCooldown(skill.SkillId))
                        {
                            continue;
                        }
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RefreshSkillQueue: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, StartAiSkill={skill.SkillId}");
                        _skillQueue.Enqueue(skill);
                        _startingSkillAlreadyUsed = true;
                    }
                }

                var availableSkillList = RequestAvailableSkillList(selectedSkillList.SkillLists);
                if (availableSkillList.Exists(list => list.Skills.Exists(skill => IsReady(skill, targetDist))))
                    availableSkillList.RemoveAll(list => !list.Skills.Exists(skill => IsReady(skill, targetDist)));

                // then add from skillLists
                var skillList = availableSkillList.RandomElementByWeight(s => s.Dice);
                if (skillList == null)
                    return _skillQueue.Count > 0;
                if (Logger.IsTraceEnabled)
                    Logger.Trace($"RefreshSkillQueue: Dice Check: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, healthRange=[{skillList.HealthRangeMin}.{skillList.HealthRangeMax}], timeElapsed={(DateTime.UtcNow - _combatStartTime).TotalSeconds}, timeRange=[{skillList.TimeRangeStart}.{skillList.TimeRangeEnd}], skills Count={skillList.Skills.Count}, Dice={skillList.Dice}");

                foreach (var skill in skillList.Skills)
                {
                    if (Ai.Owner.Cooldowns.CheckCooldown(skill.SkillId))
                    {
                        continue;
                    }
                    var template = SkillManager.Instance.GetSkillTemplate(skill.SkillId);
                    if (template == null) { continue; }
                    if (targetDist >= template.MinRange && targetDist <= template.MaxRange || template.TargetType == SkillTargetType.Self)
                    {
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RefreshSkillQueue: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, trgDist={targetDist}, rangeDist=[{template.MinRange}.{template.MaxRange}], skill={skill.SkillId}");
                        _skillQueue.Enqueue(skill);
                    }
                    if (Logger.IsTraceEnabled)
                        Logger.Trace($"RefreshSkillQueue: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, skill={skill.SkillId}");
                }
            }

            return _skillQueue.Count > 0;
        }

        if (Ai.Owner.Template.BaseSkillId == 0) { return false; }

        var item = new AiSkill
        {
            SkillId = (uint)Ai.Owner.Template.BaseSkillId, Strafe = Ai.Owner.Template.BaseSkillStrafe, Delay = Ai.Owner.Template.BaseSkillDelay
        };
        if (Logger.IsTraceEnabled)
            Logger.Trace($"RefreshSkillQueue: Use BaseSkill: Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, skill={item.SkillId}");
        _skillQueue.Enqueue(item);

        return true;
    }

    private bool HasReadySkill(AiSkillList list, float targetDist)
    {
        return (!_startingSkillAlreadyUsed && list.StartAiSkills.Exists(skill => !Ai.Owner.Cooldowns.CheckCooldown(skill.SkillId)))
               || RequestAvailableSkillList(list.SkillLists).Exists(skills => skills.Skills.Exists(skill => IsReady(skill, targetDist)));
    }

    private bool IsReady(AiSkill skill, float targetDist)
    {
        return !Ai.Owner.Cooldowns.CheckCooldown(skill.SkillId)
               && SkillManager.Instance.GetSkillTemplate(skill.SkillId) is { } template
               && ((targetDist >= template.MinRange && targetDist <= template.MaxRange) || template.TargetType == SkillTargetType.Self);
    }

    private List<AiSkillList> RequestAvailableAiSkillList(List<AiSkillList> aiSkillLists)
    {
        var healthRatio = (int)((float)Ai.Owner.Hp / Ai.Owner.MaxHp * 100);

        var baseList = aiSkillLists.AsEnumerable();
        var timeElapsed = (DateTime.UtcNow - _combatStartTime).TotalSeconds;

        var availableSkillLists = new List<AiSkillList>();
        foreach (var s in baseList)
        {
            // first, let's select the allowed skills based on life value
            if ((s.HealthRangeMin == 0 && s.HealthRangeMax == 0) || (s.HealthRangeMin < healthRatio && healthRatio <= s.HealthRangeMax))
            {
                if (Logger.IsTraceEnabled)
                    Logger.Trace($"RequestAvailableSkillList: HealthCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], SkillLists Count={s.SkillLists.Count}, Dice={s.Dice}");

                // then, select the allowed skills by time
                if ((s.TimeRangeStart >= 0 && s.TimeRangeEnd > 0) || (s.TimeRangeStart > 0 && s.TimeRangeEnd >= 0))
                {
                    if (s.TimeRangeStart <= timeElapsed && s.TimeRangeEnd == 0)
                    {
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], SkillLists Count={s.SkillLists.Count}, Dice= {s.Dice}");

                        availableSkillLists.Add(s);
                    }
                    else if (s.TimeRangeStart <= timeElapsed && timeElapsed <= s.TimeRangeEnd)
                    {
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], SkillLists Count={s.SkillLists.Count}, Dice= {s.Dice}");

                        availableSkillLists.Add(s);
                    }
                }
                else if (s.TimeRangeStart == 0 && s.TimeRangeEnd == 0)
                {
                    if (Logger.IsTraceEnabled)
                        Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], SkillLists Count={s.SkillLists.Count}, Dice= {s.Dice}");

                    availableSkillLists.Add(s);
                }
            }
        }

        return availableSkillLists;
    }

    private List<SkillList> RequestAvailableSkillList(List<SkillList> skillLists)
    {
        var healthRatio = (int)((float)Ai.Owner.Hp / Ai.Owner.MaxHp * 100);

        var baseList = skillLists.AsEnumerable();
        var timeElapsed = (DateTime.UtcNow - _combatStartTime).TotalSeconds;

        var availableSkillLists = new List<SkillList>();
        foreach (var s in baseList)
        {
            // first, let's select the allowed skills based on life value
            if ((s.HealthRangeMin == 0 && s.HealthRangeMax == 0) || (s.HealthRangeMin < healthRatio && healthRatio <= s.HealthRangeMax))
            {
                if (Logger.IsTraceEnabled)
                    Logger.Trace($"RequestAvailableSkillList: HealthCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], skills Count={s.Skills.Count}, Dice={s.Dice}");

                // then, select the allowed skills by time
                if ((s.TimeRangeStart >= 0 && s.TimeRangeEnd > 0) || (s.TimeRangeStart > 0 && s.TimeRangeEnd >= 0))
                {
                    if (s.TimeRangeStart <= timeElapsed && s.TimeRangeEnd == 0)
                    {
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], skills Count={s.Skills.Count}, Dice= {s.Dice}");

                        availableSkillLists.Add(s);
                    }
                    else if (s.TimeRangeStart <= timeElapsed && timeElapsed <= s.TimeRangeEnd)
                    {
                        if (Logger.IsTraceEnabled)
                            Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], skills Count={s.Skills.Count}, Dice= {s.Dice}");

                        availableSkillLists.Add(s);
                    }
                }
                else if (s.TimeRangeStart == 0 && s.TimeRangeEnd == 0)
                {
                    if (Logger.IsTraceEnabled)
                        Logger.Trace($"RequestAvailableSkillList: TimeCheck passed successfully for Ai.Owner={Ai.Owner.ObjId}:{Ai.Owner.TemplateId}, health={healthRatio}, healthRange=[{s.HealthRangeMin}.{s.HealthRangeMax}], timeElapsed={timeElapsed}, timeRange=[{s.TimeRangeStart}.{s.TimeRangeEnd}], skills Count={s.Skills.Count}, Dice= {s.Dice}");

                    availableSkillLists.Add(s);
                }
            }
        }

        return availableSkillLists;
    }

    /// <summary>
    /// Returns nearby players within range, in front, and not greeted recently.
    /// </summary>
    public static List<Character> GetPlayersInRange(
        Unit owner,
        float range,
        double fovScale,
        Dictionary<uint, DateTime> greeted,
        TimeSpan cooldown)
    {
        var now = DateTime.UtcNow;

        return WorldManager
            .GetAround<Character>(owner, range, true)
            .Where(p => MathUtil.IsFront(owner, p, fovScale))
            .Where(p => !greeted.TryGetValue(p.ObjId, out var last) || now - last >= cooldown)
            .ToList();
    }
}
