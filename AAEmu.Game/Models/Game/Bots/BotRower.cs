using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Units;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The decisions about rowboats that need no game state, so they can be tested on their own
/// </summary>
public static class BotRowerRules
{
    /// <summary>Distance between two places where the depth of the water is looked at, in meters</summary>
    private const float SampleStep = 5f;

    /// <summary>A bot rows its own boat after its leader's boat from this distance on, in meters</summary>
    public const float FollowDistance = 20f;

    /// <summary>
    /// How far the water stays deep on the straight way to a goal
    /// </summary>
    /// <param name="isDeep">Whether a boat floats at a place</param>
    /// <param name="upTo">Water beyond this many meters does not matter</param>
    /// <returns>In meters, at most the distance to the goal</returns>
    public static float OpenWater(Func<float, float, bool> isDeep, Vector3 from, Vector3 to, float upTo)
    {
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var distance = MathF.Sqrt(dx * dx + dy * dy);
        var end = MathF.Min(distance, upTo);
        if (distance <= 0f)
            return 0f;

        for (var at = 0f; at < end; at += SampleStep)
        {
            if (!isDeep(from.X + dx / distance * at, from.Y + dy / distance * at))
                return MathF.Max(0f, at - SampleStep);
        }

        return end;
    }

    /// <summary>
    /// How much open water has to lie ahead before a bot calls its boat
    /// </summary>
    /// <param name="distance">To the goal in meters</param>
    /// <param name="leaderIsAfloat">True when the bot follows somebody who is in a boat</param>
    /// <param name="minDistance">The setting for trips of its own</param>
    /// <returns>Null when the way is too short for a boat</returns>
    public static float? WaterNeeded(float distance, bool leaderIsAfloat, float minDistance)
    {
        var needed = leaderIsAfloat ? FollowDistance : MathF.Max(minDistance, FollowDistance);
        return distance >= needed ? needed : null;
    }

    /// <summary>
    /// How far behind the boat of its leader a bot stays. Bots that follow the same leader keep different distances.
    /// </summary>
    public static float KeepBehind(uint characterId)
    {
        return 12f + characterId % 4 * 6f;
    }

    /// <summary>
    /// How fast a boat should follow another one
    /// </summary>
    /// <param name="wanted">The speed the course allows, in meters per second</param>
    /// <param name="gap">How much too far behind it is, in meters</param>
    public static float FollowSpeed(float wanted, float gap)
    {
        return Math.Clamp(gap * 0.5f, 0f, MathF.Max(0f, wanted));
    }

    /// <summary>
    /// Whether a place on a boat is meant for a passenger. The others steer it or work a cannon.
    /// </summary>
    public static bool IsPassengerSeat(AttachPointKind point, uint skillId)
    {
        return skillId > 0 && point is >= AttachPointKind.Passenger0 and <= AttachPointKind.Passenger6;
    }
}

/// <summary>
/// Has a bot use rowboats. It takes a free seat in the boat of whoever it follows, and rows a boat of its own over
/// water that is too wide to swim. The boat is called with its scroll and sent away at the other shore.
/// </summary>
public class BotRower(Bot bot)
{
    private enum Stage
    {
        None,
        Calling,
        Boarding,
        Rowing,
        TakingSeat,
        Seated
    }

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>Scroll of the rowboat</summary>
    private const uint BoatItemId = 15817;

    /// <summary>A boat floats freely in water this deep, in meters</summary>
    private const float BoatDepth = 1.5f;

    private const float BoardRange = 12f;
    private const float SeatRange = 8f;

    /// <summary>A bot gets out of its boat this close to a goal in the water, in meters</summary>
    private const float GoalRange = 10f;

    /// <summary>How far in front of the boat the shore is noticed, in meters</summary>
    private const float ShoreRange = 7f;

    /// <summary>Nobody calls a boat while another one lies this close to where it would appear, in meters</summary>
    private const float BoatRoom = 7f;

    /// <summary>A called boat appears this far in front of the bot, in meters</summary>
    private const float CallDistance = 5f;

    /// <summary>A boat that moved less than this and did not turn hangs on something, in meters</summary>
    private const float StuckDistance = 4f;
    private const float StuckTurn = 20f;

    private static readonly TimeSpan s_look = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_lookAgain = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan s_callLimit = TimeSpan.FromSeconds(14);
    private static readonly TimeSpan s_boardLimit = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan s_seatLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan s_stuckAfter = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan s_noProgressAfter = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_afterRide = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_afterFailure = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan s_withoutBoat = TimeSpan.FromMinutes(30);

    /// <summary>A leader who is out of the boat for a moment does not have the bot jump into the water</summary>
    private static readonly TimeSpan s_leaderGone = TimeSpan.FromSeconds(3);

    private static int s_active;
    private static int s_trips;
    private static int s_seats;
    private static int s_failed;
    private static int s_stuck;
    private static int s_failuresLogged;

    private Stage _stage;
    private DateTime _limit;
    private DateTime _nextLook;
    private DateTime _strayUntil;
    private bool _called;
    private bool _counted;
    private volatile Slave _boat;
    private volatile Task _leaving;
    private DateTime _leaderSeenAt;
    private DateTime _checkedAt;
    private Vector3 _checkedPlace;
    private float _checkedHeading;
    private DateTime _progressAt;
    private Vector3 _progressGoal;
    private float _bestDistance;
    private float _lastHeading;
    private DateTime _lastSteer;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For /bot info</summary>
    public static string Diagnostics => $"{s_trips} trips in rowboats, {s_active} under way, {s_seats} times a passenger, {s_failed} given up, {s_stuck} got stuck";

    /// <summary>True while the bot calls a boat or sits in one</summary>
    public bool IsBusy => _stage != Stage.None;

    /// <summary>What the bot is doing, for the bot list</summary>
    public string Status => _stage switch
    {
        Stage.Calling => "calling its rowboat",
        Stage.Boarding => "getting into its rowboat",
        Stage.Rowing => "rowing",
        _ => "sitting in a boat"
    };

    /// <summary>
    /// The boat a character sits in or stands on, null when it is on none
    /// </summary>
    public static Slave BoatOf(Character character)
    {
        for (var place = character?.Transform.Parent ?? character?.Transform.StickyParent; place != null; place = place.Parent)
        {
            if (place.GameObject is Slave boat)
                return boat.Template?.IsABoat() == true ? boat : null;
        }

        return null;
    }

    /// <summary>
    /// Called on every decision tick
    /// </summary>
    /// <param name="character">The bot's character</param>
    /// <param name="now">Current time</param>
    /// <param name="isFree">False when the bot is busy with something that keeps it out of a boat</param>
    /// <returns>True while the bot does nothing else</returns>
    public bool Update(Character character, DateTime now, bool isFree)
    {
        try
        {
            switch (_stage)
            {
                case Stage.None:
                    RemoveStray(character, now);
                    if (now < _nextLook)
                        return false;

                    _nextLook = now + s_look;
                    return isFree && Config.Rowboats && (TakeSeat(character, now) || Begin(character, now));
                case Stage.Calling:
                    Call(character, now);
                    break;
                case Stage.Boarding:
                    Board(character, now);
                    break;
                case Stage.Rowing:
                    Row(character, now);
                    break;
                case Stage.TakingSeat:
                    if (IsAboard(character, _boat))
                    {
                        Interlocked.Increment(ref s_seats);
                        _leaderSeenAt = now;
                        Enter(Stage.Seated, default);
                    }
                    else if (now > _limit)
                    {
                        End(now + s_afterRide);
                    }

                    break;
                case Stage.Seated:
                    Sit(character, now);
                    break;
            }
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name} had trouble with a boat");
            LetGo(character);
            _nextLook = now + s_afterFailure;
        }

        return IsBusy;
    }

    private void Enter(Stage stage, DateTime limit)
    {
        _stage = stage;
        _limit = limit;
    }

    #region Passenger

    private bool TakeSeat(Character character, DateTime now)
    {
        if (BoatOf(bot.Mover.FollowTarget) is not { IsDead: false } boat || boat.ParentWorld != character.ParentWorld)
            return false;

        var position = character.Transform.World.Position;
        foreach (var doodad in boat.AttachedDoodads.ToArray())
        {
            if (Flat(position, doodad.Transform.World.Position) > SeatRange || FreeSeat(boat, doodad) is not { } skillId)
                continue;

            bot.Brain.Pet.Dismiss(character);
            if (character.IsRiding)
                bot.Brain.DismountLostMount(character);
            if (BotGatherer.UseDoodad(character, doodad, skillId) != SkillResult.Success)
                continue;

            _boat = boat;
            bot.Mover.PauseUntil(now + s_seatLimit);
            Enter(Stage.TakingSeat, now + s_seatLimit);
            return true;
        }

        return false;
    }

    /// <summary>
    /// The skill that takes a seat
    /// </summary>
    /// <returns>Null when the seat is taken or not for a passenger</returns>
    private static uint? FreeSeat(Slave boat, Doodad doodad)
    {
        foreach (var func in DoodadManager.Instance.GetFuncsForGroup(doodad.FuncGroupId))
        {
            if (func.FuncType != nameof(DoodadFuncAttachment)
                || DoodadManager.Instance.GetFuncTemplate(func.FuncId, func.FuncType) is not DoodadFuncAttachment seat
                || !BotRowerRules.IsPassengerSeat(seat.AttachPointId, func.SkillId))
                continue;

            // A bench keeps its own list, a single seat is a place on the boat itself
            var isFree = seat.BondKindId > BondKind.BondInvalid
                ? doodad.Seat.HasFreeSeat(doodad.ObjId)
                : !boat.AttachedCharacters.ContainsKey(seat.AttachPointId);
            return isFree ? func.SkillId : null;
        }

        return null;
    }

    private static bool IsAboard(Character character, Slave boat)
    {
        return boat is { IsDead: false } && boat.ObjId != 0 && BoatOf(character) == boat;
    }

    private void Sit(Character character, DateTime now)
    {
        if (!IsAboard(character, _boat))
        {
            LeaveSeat(character);
            End(now + s_afterRide);
            return;
        }

        if (BoatOf(bot.Mover.FollowTarget) == _boat)
        {
            _leaderSeenAt = now;
        }
        else if (now - _leaderSeenAt > s_leaderGone)
        {
            LeaveSeat(character);
            End(now + s_look);
        }
    }

    private void LeaveSeat(Character character)
    {
        if (character.Bonding != null)
            BotChair.Leave(bot, character);
        else if (_boat is { } boat && boat.AttachedCharacters.Values.Contains(character))
            GetOff(boat);
    }

    #endregion

    #region Own boat

    /// <summary>
    /// Has the bot call its boat when enough open water lies ahead of it
    /// </summary>
    private bool Begin(Character character, DateTime now)
    {
        if (!bot.Mover.IsSwimming || character.IsRiding || character.SkillTask != null || bot.Mover.Goal is not { } goal)
            return false;

        var leader = bot.Mover.FollowTarget;
        var place = character.Transform.World.Position;
        if (BotRowerRules.WaterNeeded(Flat(place, goal), BoatOf(leader) != null, Config.RowMinDistance) is not { } needed)
            return false;

        // Bots that come along with a player are not held back by the others
        var isWithPlayer = leader != null && !BotManager.IsBot(leader);
        if ((!isWithPlayer && s_active >= Config.RowMaxActive) || _leaving is { IsCompleted: false }
            || character.ParentWorld.SlaveManager.GetActiveSlaveByOwnerObjId(character.ObjId) != null)
            return false;

        _nextLook = now + s_lookAgain;
        if (BotRowerRules.OpenWater((x, y) => IsDeep(character, x, y, place.Z), place, goal, needed) < needed)
            return false;

        if (IsTaken(character, place, goal))
            return false;

        if (FindBoat(character) == null)
        {
            _nextLook = now + s_withoutBoat;
            return false;
        }

        bot.Brain.Pet.Dismiss(character);
        bot.Mover.PauseUntil(now + s_callLimit);
        _called = false;
        _counted = true;
        Interlocked.Increment(ref s_active);
        Enter(Stage.Calling, now + s_callLimit);
        return true;
    }

    private static bool IsDeep(Character character, float x, float y, float z)
    {
        if (!BotMover.InsideWorld(character, x, y))
            return false;

        var floor = WorldManager.Instance.GetFloor(character.Transform.ZoneId, x, y, z);
        return BotSteering.SwimHeight(floor, BotMover.WaterSurface(character, x, y, floor, z), BoatDepth, 0f).HasValue;
    }

    private static bool IsTaken(Character character, Vector3 place, Vector3 goal)
    {
        var way = Vector2.Normalize(new Vector2(goal.X - place.X, goal.Y - place.Y)) * CallDistance;
        var spot = new Vector3(place.X + way.X, place.Y + way.Y, place.Z);
        return WorldManager.GetAround<Slave>(character, 30f)
            .Any(other => other.Template.IsABoat() && Flat(other.Transform.World.Position, spot) < BoatRoom);
    }

    private static Item FindBoat(Character character)
    {
        var item = character.Inventory.Bag.Items.FirstOrDefault(item => item?.TemplateId == BoatItemId);
        if (item != null || !Config.GiveRowboats || character.Inventory.Bag.FreeSlotCount < 1)
            return item;

        item = ItemManager.Instance.Create(BoatItemId, 1, 0);
        return item?.Template is SummonSlaveTemplate && character.Inventory.Bag.AddOrMoveExistingItem(ItemTaskType.Invalid, item) ? item : null;
    }

    private void Call(Character character, DateTime now)
    {
        if (character.ParentWorld.SlaveManager.GetActiveSlaveByOwnerObjId(character.ObjId) is { IsVisible: true } boat && boat.Template.IsABoat())
        {
            _boat = boat;
            Enter(Stage.Boarding, now + s_boardLimit);
            return;
        }

        if (now > _limit || character.IsInBattle)
        {
            GiveUp(character, now, character.IsInBattle ? "it was attacked" : "no boat came");
            return;
        }

        // The boat appears where the bot looks, once it has come to a stop
        if (_called || character.SkillTask != null || bot.Mover.Goal is not { } goal || !bot.Mover.Look(goal))
            return;

        var item = FindBoat(character);
        if (item == null || SkillManager.Instance.GetSkillTemplate(item.Template.UseSkillId) is not { } template)
        {
            GiveUp(character, now, "it has no boat");
            return;
        }

        var place = character.Transform.World.Position;
        var caster = new SkillItem { ObjId = character.ObjId, ItemId = item.Id };
        var target = new SkillCastPositionTarget { PosX = place.X, PosY = place.Y, PosZ = place.Z };
        var result = new Skill(template, character).Use(character, caster, target, SkillObject.GetByType(SkillObjectType.None), true, out _);
        if (result == SkillResult.Success)
            _called = true;
        else
            GiveUp(character, now, $"the call was refused with {result}");
    }

    private void Board(Character character, DateTime now)
    {
        var boat = _boat;
        if (boat == null || boat.IsDead || boat.ObjId == 0)
        {
            GiveUp(character, now, "the boat is gone");
            return;
        }

        if (boat.SpawnTime.AddSeconds(boat.Template.PortalTime + 0.5f) > DateTime.UtcNow)
            return;

        if (Flat(character.Transform.World.Position, boat.Transform.World.Position) > BoardRange)
        {
            // The boat lies on the way the bot swims anyway
            bot.Mover.PauseUntil(default);
            if (now > _limit)
                GiveUp(character, now, "the boat is out of reach");
            return;
        }

        var tlId = boat.TlId;
        bot.Send<CSBindSlavePacket>(stream => stream.Write(tlId));
        if (!BotSailor.IsAtHelm(character, boat))
        {
            GiveUp(character, now, "it could not get in");
            return;
        }

        Interlocked.Increment(ref s_trips);
        bot.Mover.ClearPath();
        bot.Mover.PauseUntil(default);
        _checkedAt = now;
        _checkedPlace = boat.Transform.World.Position;
        _progressAt = now;
        _bestDistance = float.MaxValue;
        _lastSteer = default;
        Enter(Stage.Rowing, default);
    }

    private void Row(Character character, DateTime now)
    {
        var boat = _boat;
        if (boat == null || boat.IsDead || boat.ObjId == 0 || !BotSailor.IsAtHelm(character, boat) || boat.PhysicsState is not { } hull)
        {
            GiveUp(character, now, "the boat is lost");
            return;
        }

        if (bot.Mover.Goal is not { } goal)
        {
            Land(character, now + s_afterRide);
            return;
        }

        var place = boat.Transform.World.Position;
        var distance = Flat(place, goal);
        var yaw = boat.Transform.World.Rotation.Z;
        var (forwardX, forwardY) = (-MathF.Sin(yaw), MathF.Cos(yaw));
        var heading = MathF.Atan2(forwardY, forwardX) * 180f / MathF.PI;
        var velocity = hull.Pose.Velocity;
        var speed = velocity.X * forwardX + velocity.Y * forwardY;
        var seconds = (float)(now - _lastSteer).TotalSeconds;
        var turn = seconds is > 0.05f and < 2f ? MathF.IEEERemainder(heading - _lastHeading, 360f) / seconds : 0f;
        _lastHeading = heading;
        _lastSteer = now;

        var leaderIsAfloat = BoatOf(bot.Mover.FollowTarget) != null;
        var gap = leaderIsAfloat ? distance - BotRowerRules.KeepBehind(character.Id) : distance;
        if (leaderIsAfloat && gap <= 0f)
        {
            _checkedAt = _progressAt = now;
            BotSailor.Steer(bot, boat, BotSailorRules.Throttle(speed, 0f), 0);
            return;
        }

        // A bot nobody watches decides less often, so it has to look further ahead
        var ahead = ShoreRange + MathF.Max(0f, speed) * Math.Clamp(seconds, 0f, 5f);
        var part = MathF.Min(1f, ahead / MathF.Max(distance, 0.1f));
        var isAtShore = !IsDeep(character, place.X + (goal.X - place.X) * part, place.Y + (goal.Y - place.Y) * part, place.Z);
        if (isAtShore || (!leaderIsAfloat && distance <= GoalRange))
        {
            Land(character, now + s_afterRide);
            return;
        }

        if (IsHeldUp(place, heading, goal, distance, leaderIsAfloat, now))
        {
            Interlocked.Increment(ref s_stuck);
            Land(character, now + s_afterFailure);
            return;
        }

        var offCourse = MathF.IEEERemainder(MathF.Atan2(goal.Y - place.Y, goal.X - place.X) * 180f / MathF.PI - heading, 360f);
        var wanted = BotSailorRules.WantedSpeed(offCourse, distance, false, boat.ShipModel?.Velocity ?? 6f);
        if (leaderIsAfloat)
            wanted = BotRowerRules.FollowSpeed(wanted, gap);
        BotSailor.Steer(bot, boat, BotSailorRules.Throttle(speed, wanted), BotSailorRules.Rudder(offCourse, turn));
    }

    /// <summary>
    /// Whether the boat hangs on something or does not get any closer to where it should go
    /// </summary>
    private bool IsHeldUp(Vector3 place, float heading, Vector3 goal, float distance, bool leaderIsAfloat, DateTime now)
    {
        if (Flat(place, _checkedPlace) >= StuckDistance || MathF.Abs(MathF.IEEERemainder(heading - _checkedHeading, 360f)) >= StuckTurn)
        {
            _checkedPlace = place;
            _checkedHeading = heading;
            _checkedAt = now;
        }

        if (leaderIsAfloat || distance < _bestDistance - StuckDistance || Flat(goal, _progressGoal) > StuckDistance)
        {
            _bestDistance = distance;
            _progressGoal = goal;
            _progressAt = now;
        }

        return now - _checkedAt > s_stuckAfter || now - _progressAt > s_noProgressAfter;
    }

    private void GetOff(Slave boat)
    {
        var tlId = boat.TlId;
        bot.Send<CSDiscardSlavePacket>(stream => stream.Write(tlId));
        bot.Mover.ClearPath();
    }

    /// <summary>
    /// Gets out of the boat and sends it away, the bot swims or walks the rest
    /// </summary>
    private void Land(Character character, DateTime nextLook)
    {
        if (_boat is { } boat)
        {
            if (BotSailor.IsAtHelm(character, boat))
                GetOff(boat);
            _leaving = BotSailor.Remove(bot, character, boat);
        }

        End(nextLook);
    }

    private void GiveUp(Character character, DateTime now, string reason)
    {
        Interlocked.Increment(ref s_failed);
        if (Interlocked.Increment(ref s_failuresLogged) <= 20)
        {
            var place = character.Transform.World.Position;
            Logger.Info($"Bot {bot.Name} gave up on its rowboat while {Status} at {place.X:0} {place.Y:0}: {reason}");
        }

        // The boat of a call that was given up may still appear
        if (_called && _boat == null)
            _strayUntil = now + s_callLimit;
        Land(character, now + s_afterFailure);
    }

    private void RemoveStray(Character character, DateTime now)
    {
        if (now >= _strayUntil)
            return;

        if (character.ParentWorld?.SlaveManager.GetActiveSlaveByOwnerObjId(character.ObjId) is { IsVisible: true } boat
            && boat.SummoningItem?.TemplateId == BoatItemId)
        {
            _strayUntil = default;
            _leaving = BotSailor.Remove(bot, character, boat);
        }
    }

    #endregion

    private void End(DateTime nextLook)
    {
        if (_counted)
            Interlocked.Decrement(ref s_active);
        _counted = false;
        _called = false;
        _boat = null;
        _stage = Stage.None;
        _nextLook = nextLook;
        bot.Mover.PauseUntil(default);
    }

    /// <summary>
    /// Gets out of the boat at once, for a bot that died or is taken somewhere else
    /// </summary>
    public void LetGo(Character character)
    {
        if (_stage == Stage.None)
            return;

        if (_stage is Stage.TakingSeat or Stage.Seated)
        {
            LeaveSeat(character);
            End(default);
            return;
        }

        if (_called && _boat == null)
            _strayUntil = DateTime.UtcNow + s_callLimit;
        Land(character, default);
    }

    /// <summary>
    /// Forgets everything when the bot leaves the world, the game itself frees the seat and removes the boat
    /// </summary>
    public void Reset()
    {
        _strayUntil = default;
        if (_stage != Stage.None)
            End(default);
        _nextLook = default;
    }

    private static float Flat(Vector3 a, Vector3 b)
    {
        return BotDungeonRules.Flat(a, b);
    }
}
