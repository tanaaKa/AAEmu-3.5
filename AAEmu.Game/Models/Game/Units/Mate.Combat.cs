using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.AI.AStar;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects.Enums;
using AAEmu.Game.Models.Game.Skills.SkillControllers;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Units.Movements;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Models.Tasks.Mate;
using AAEmu.Game.Physics.Static;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// The fight of a pet. The client only reports the order to attack and the chosen mode, the server does the rest.
/// </summary>
public sealed partial class Mate
{
    /// <summary>Reach of a pet without a weapon, the same value the skill check uses</summary>
    private const float SwingRange = 3f;

    /// <summary>A pet gives up when its owner is farther away than this</summary>
    private const float LeashRange = 50f;

    /// <summary>How far around the owner a pet notices an attacker</summary>
    private const float DefendRange = 30f;

    /// <summary>How far an aggressive pet looks for monsters on its own</summary>
    private const float HuntRange = 10f;

    private const float FallbackSpeed = 5f;

    private static readonly TimeSpan s_fightInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan s_lookInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_giveUpAfter = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan s_forgetAfter = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_routeInterval = TimeSpan.FromSeconds(2);

    private readonly Lock _fightLock = new();
    private MateFightTask _fightTask;
    private WalkerCollision.Probe _walkProbe;
    private readonly Queue<Vector3> _route = new();
    private Vector3 _routeGoal;
    private DateTime _nextRoute;
    private Unit _prey;
    private int _isFightStepRunning;
    private DateTime _lastFightStep;
    private DateTime _nextSwing;
    private DateTime _nextLook;
    private DateTime _lastProgress;
    private float _closestDistance;
    private bool _isWalkingToPrey;
    private uint _unreachableObjId;
    private DateTime _unreachableUntil;

    /// <summary>True while the server moves this pet, the positions the client of the owner reports do not count then</summary>
    public bool IsFighting => _prey != null;

    private bool LooksForEnemies => UserState is (byte)MateState.Protective or (byte)MateState.Aggressive;

    private bool IsRidden => Passengers.TryGetValue(AttachPointKind.Driver, out var driver) && driver._objId != 0;

    public override float BaseMoveSpeed
    {
        get
        {
            if (ModelManager.Instance.GetActorModel(ModelId)?.Stances is not { } stances || !stances.TryGetValue(GameStanceType.Combat, out var stance))
                return FallbackSpeed;
            var speed = Math.Min(stance.AiMoveSpeedRun, stance.MaxSpeed);
            return speed > 0f ? speed : FallbackSpeed;
        }
    }

    /// <summary>
    /// Sends the pet at a target, whatever mode it is in
    /// </summary>
    /// <returns>False when the pet may not attack this target</returns>
    public bool OrderAttack(Unit target)
    {
        LetGoOfObject();
        if (!MayFight(GetOwnerCharacter(), target))
            return false;

        lock (_fightLock)
        {
            _unreachableObjId = 0;
            BeginFight(target);
            StartFightTask();
        }
        return true;
    }

    /// <summary>
    /// Sets the mode chosen in the pet window. A pet that follows or waits stops its fight.
    /// </summary>
    public void SetUserState(byte state)
    {
        UserState = state;
        if (LooksForEnemies)
        {
            lock (_fightLock)
                StartFightTask();
            return;
        }

        StopFight();
    }

    /// <summary>
    /// Ends the current fight. A defensive or aggressive pet goes on looking for enemies.
    /// </summary>
    public void StopFight()
    {
        lock (_fightLock)
        {
            EndFight();
            if (!LooksForEnemies)
                StopFightTask();
        }
    }

    /// <summary>
    /// Ends everything, for a pet that leaves the world
    /// </summary>
    internal void RetireFromFighting()
    {
        lock (_fightLock)
        {
            EndFight();
            StopFightTask();
        }
    }

    /// <summary>
    /// One step of the chase, one swing or one look around
    /// </summary>
    internal void FightStep()
    {
        // The next step may come due while a slow one still runs
        if (Interlocked.Exchange(ref _isFightStepRunning, 1) != 0)
            return;

        try
        {
            if (ChoosePrey() is { } prey)
                Pursue(prey);
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Pet {Name} ({ObjId}) had trouble in its fight");
            StopFight();
        }
        finally
        {
            Volatile.Write(ref _isFightStepRunning, 0);
        }
    }

    private Unit ChoosePrey()
    {
        lock (_fightLock)
        {
            if (_fightTask == null)
                return null;

            var owner = GetOwnerCharacter();
            if (IsDead || owner == null || !ReferenceEquals(ParentWorld?.GetUnit(ObjId), this))
            {
                EndFight();
                StopFightTask();
                return null;
            }

            if (_prey != null && !MayFight(owner, _prey))
                EndFight();
            if (_prey != null)
                return _prey;

            if (!LooksForEnemies)
            {
                StopFightTask();
                return null;
            }

            var now = DateTime.UtcNow;
            if (now < _nextLook)
                return null;
            _nextLook = now + s_lookInterval;
            if (FindEnemy(owner) is { } enemy)
                BeginFight(enemy);
            return _prey;
        }
    }

    private bool MayFight(Character owner, Unit target)
    {
        if (owner == null || owner.IsDead || IsDead || IsRidden || target == null || target.IsDead || target.ObjId == ObjId)
            return false;
        if (!ReferenceEquals(ParentWorld?.GetUnit(target.ObjId), target))
            return false;
        // The rules for safe zones only look at players, so the owner has to be allowed to attack as well
        return GetDistanceTo(owner) <= LeashRange && owner.GetDistanceTo(target) <= LeashRange
               && owner.CanAttack(target) && CanAttack(target) && owner.CanSeeTarget(target);
    }

    private void BeginFight(Unit target)
    {
        if (ReferenceEquals(_prey, target))
            return;

        _prey = target;
        _closestDistance = float.MaxValue;
        _nextRoute = DateTime.MinValue;
        _lastProgress = _lastFightStep = DateTime.UtcNow;
        LearnFightSkills();
        StartWatchingOwnerView();
        ShowTarget(target);
    }

    private void EndFight()
    {
        if (_prey == null)
            return;

        _prey = null;
        ReportFight();
        ShowTarget(null);
        if (!IsDead)
            Stand(null);
    }

    private void ShowTarget(Unit target)
    {
        if (ReferenceEquals(CurrentTarget, target))
            return;
        CurrentTarget = target;
        BroadcastPacket(new SCTargetChangedPacket(ObjId, target?.ObjId ?? 0), true);
    }

    private void StartFightTask()
    {
        if (_fightTask != null)
            return;
        _fightTask = new MateFightTask(this);
        TaskManager.Instance.Schedule(_fightTask, s_fightInterval, s_fightInterval);
    }

    private void StopFightTask()
    {
        if (_fightTask == null)
            return;
        TaskManager.Instance.Cancel(_fightTask);
        _fightTask = null;
    }

    /// <summary>
    /// A defensive pet fights whoever attacks it or its owner.
    /// An aggressive pet also joins the fights of its owner and goes for dangerous monsters close by.
    /// </summary>
    private Unit FindEnemy(Character owner)
    {
        var around = WorldManager.GetAround<Unit>(owner, DefendRange);
        var enemies = around.Where(unit => Threatens(unit, owner)).ToList();
        if (enemies.Count == 0 && UserState == (byte)MateState.Aggressive)
        {
            if (owner.CurrentTarget is Unit target && IsAttackedBy(target, owner))
                enemies.Add(target);
            else
                enemies.AddRange(around.Where(unit => unit is Npc { Template.Aggression: true } && GetDistanceTo(unit) <= HuntRange));
        }

        var now = DateTime.UtcNow;
        return enemies
            .Where(unit => (unit.ObjId != _unreachableObjId || now >= _unreachableUntil) && MayFight(owner, unit))
            .MinBy(unit => GetDistanceTo(unit));
    }

    private bool Threatens(Unit unit, Character owner) => unit switch
    {
        Npc npc => npc.CurrentAggroTarget is { } victim && (victim.ObjId == owner.ObjId || victim.ObjId == ObjId),
        Character player => player.ObjId != owner.ObjId && owner.IsActivelyHostile(player),
        _ => false
    };

    private static bool IsAttackedBy(Unit target, Character owner) => target switch
    {
        Npc npc => npc.AggroTable.ContainsKey(owner.ObjId),
        Character player => player.IsActivelyHostile(owner),
        _ => false
    };

    private void Pursue(Unit prey)
    {
        var now = DateTime.UtcNow;
        var seconds = MathF.Min(0.5f, (float)(now - _lastFightStep).TotalSeconds);
        _lastFightStep = now;

        var distance = GetDistanceTo(prey, true);
        if (distance < _closestDistance - 0.5f)
        {
            _closestDistance = distance;
            _lastProgress = now;
        }

        if (now - _lastProgress > s_giveUpAfter)
        {
            Logger.Debug($"Pet {Name} ({ObjId}) cannot reach {prey.ObjId}, {distance:F1} m are left");
            _unreachableObjId = prey.ObjId;
            _unreachableUntil = now + s_forgetAfter;
            StopFight();
            return;
        }

        if (IsStunned())
            return;

        CorrectOwnerView(now);

        // Nothing interrupts a skill that is being cast or a leap that is under way
        if (SkillTask != null || ActiveSkillController is { State: SkillController.SCState.Running })
            return;

        if (UseNextSkill(prey, distance, now))
            return;

        // A walking pet comes a little closer than it has to, so that a small step of the target does not start the next walk
        if (distance > SwingRange * (_isWalkingToPrey ? 0.7f : 0.95f))
        {
            if (!IsRooted())
                StepTowards(prey, distance, seconds);
            return;
        }

        if (_isWalkingToPrey)
            Stand(prey);

        if (now >= _nextSwing && GlobalCooldown < now)
            Swing(prey, now);
    }

    private void Swing(Unit prey, DateTime now)
    {
        if (Template.BaseSkillId <= 0 || SkillManager.Instance.GetSkillTemplate((uint)Template.BaseSkillId) is not { } template)
            return;

        Stand(prey);
        var result = new Skill(template, this).Use(this, new SkillCasterUnit(ObjId), new SkillCastUnitTarget(prey.ObjId),
            SkillObject.GetByType(SkillObjectType.None), true, out _);
        _nextSwing = now + TimeSpan.FromMilliseconds(SkillManager.GetAttackDelay(template, this));
        if (result == SkillResult.Success)
            _lastProgress = now;
        else
            Logger.Debug($"Pet {Name} ({ObjId}) could not hit {prey.ObjId}, {result}");
    }

    private bool IsStunned() => Buffs.HasEffectsMatchingCondition(buff => buff.Template.Stun || buff.Template.Sleep || buff.Template.KnockDown);

    /// <summary>
    /// The same conditions that hold a monster in place
    /// </summary>
    private bool IsRooted() =>
        Buffs.HasEffectsMatchingCondition(buff => buff.Template.Root || buff.Template.Fastened)
        || Buffs.CheckBuffsExcludingTags(SkillManager.Instance.GetBuffsByTagId((uint)SkillConstants.Shackle), [(uint)SkillConstants.DecreaseMoveSpeed])
        || Buffs.CheckBuffs(SkillManager.Instance.GetBuffsByTagId((uint)SkillConstants.Snare));

    private void StepTowards(Unit prey, float distance, float seconds)
    {
        // Positions on a ship or a carriage belong to that vehicle, a pet does not leave it on its own
        LetGoOfObject();
        if (Transform.Parent != null)
            return;

        var speed = BaseMoveSpeed * MoveSpeedMul;
        var from = Transform.World.Position;
        var goal = NextCorner(from, prey.Transform.World.Position, out var isDetour);
        var way = new Vector2(goal.X - from.X, goal.Y - from.Y);
        var length = way.Length();
        var step = MathF.Min(speed * seconds, isDetour ? length : MathF.Min(length, distance - SwingRange * 0.5f));
        if (length < 0.1f || step < 0.01f)
            return;

        var next = new Vector3(from.X + way.X / length * step, from.Y + way.Y / length * step, from.Z);
        if (ParentWorld?.Template is { } template && WorldManager.Instance.NpcGroundResolver is { } walls)
        {
            // The corners of a route lie close to what they lead around
            var radius = isDetour ? WalkerCollision.MinRadiusMetres : WalkerCollision.Radius(ModelSize);
            next = walls.ClipWalk(template, Transform.ZoneId, from, next, radius, _walkProbe ??= new WalkerCollision.Probe(), out var isBlocked);
            if (isBlocked && Vector2.Distance(new Vector2(from.X, from.Y), new Vector2(next.X, next.Y)) < step * 0.5f)
                PlanRoute(from, prey.Transform.World.Position);
        }
        if (MathF.Abs(next.X - from.X) + MathF.Abs(next.Y - from.Y) < 0.001f)
            return;

        next.Z = HeightAt(next, goal.Z, step);
        _isWalkingToPrey = true;
        Transform.Local.SetPosition(next.X, next.Y, next.Z);
        Face(goal);
        Transform.FinalizeTransform();

        var moveType = CreateMove(MoveTypeFlags.Moving);
        moveType.VelX = (short)Math.Clamp(way.X / length * speed * 1000f, short.MinValue, short.MaxValue);
        moveType.VelY = (short)Math.Clamp(way.Y / length * speed * 1000f, short.MinValue, short.MaxValue);
        moveType.DeltaMovement[1] = 127;
        BroadcastPacket(new SCOneUnitMovementPacket(ObjId, moveType), false);
    }

    /// <summary>
    /// The next point of the way around an obstacle, or the target itself when nothing was in the way
    /// </summary>
    private Vector3 NextCorner(Vector3 from, Vector3 goal, out bool isDetour)
    {
        if (_route.Count > 0 && Vector3.Distance(goal, _routeGoal) > 5f)
            _route.Clear();
        while (_route.TryPeek(out var corner))
        {
            if (Vector2.Distance(new Vector2(from.X, from.Y), new Vector2(corner.X, corner.Y)) > 0.5f)
            {
                isDetour = true;
                return corner;
            }
            _route.Dequeue();
            _lastProgress = DateTime.UtcNow;
        }

        isDetour = false;
        return goal;
    }

    private void PlanRoute(Vector3 from, Vector3 goal)
    {
        var now = DateTime.UtcNow;
        if (now < _nextRoute)
            return;

        _nextRoute = now + s_routeInterval;
        _route.Clear();
        _routeGoal = goal;
        // The first point of a route is the place the pet stands on
        foreach (var corner in (new PathNode { ZoneKey = Transform.ZoneId }.FindPath(ParentWorld, from, goal) ?? []).Skip(1))
            _route.Enqueue(corner);
    }

    private float HeightAt(Vector3 place, float goalZ, float step)
    {
        var floor = WorldManager.Instance.GetFloor(Transform.ZoneId, place.X, place.Y, place.Z);
        if (!NpcGroundResolver.IsUsableHeight(floor))
            return goalZ;
        // In water the pet swims to the height of its target and does not walk on the ground below
        if (ParentWorld.IsWater(place with { Z = floor + 1f }))
            return MathF.Max(floor, place.Z + Math.Clamp(goalZ - place.Z, -step, step));
        return floor;
    }

    private void Stand(Unit prey)
    {
        _isWalkingToPrey = false;
        _route.Clear();
        if (prey != null)
            Face(prey.Transform.World.Position);
        BroadcastPacket(new SCOneUnitMovementPacket(ObjId, CreateMove(MoveTypeFlags.Stopping)), false);
    }

    private void Face(Vector3 place)
    {
        if (Transform.Parent == null)
            Transform.Local.SetRotationDegree(0f, 0f, (float)MathUtil.CalculateAngleFrom(Transform.World.Position, place) - 90f);
    }

    private UnitMoveType CreateMove(MoveTypeFlags flags)
    {
        var moveType = (UnitMoveType)MoveType.GetType(MoveTypeEnum.Unit);
        moveType.X = Transform.Local.Position.X;
        moveType.Y = Transform.Local.Position.Y;
        moveType.Z = Transform.Local.Position.Z;
        moveType.RotationZ = Transform.Local.ToRollPitchYawSBytesMovement().Item3;
        moveType.DeltaMovement = new sbyte[3];
        moveType.Flags = flags | (IsInBattle ? MoveTypeFlags.InCombat : 0);
        moveType.ActorFlags = (ushort)MoveTypeActorFlags.StandingOnSolid;
        moveType.Stance = GameStanceType.Combat;
        moveType.Alertness = MoveTypeAlertness.Combat;
        moveType.Time = GetMoveTime(DateTime.UtcNow);
        return moveType;
    }
}
