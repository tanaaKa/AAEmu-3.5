using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.StaticValues;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Takes a bot that joined a player's group to the zone the player called for, where it waits until the player is there.
/// After that it goes with the player like everybody else in the group.
/// </summary>
public class BotRally(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>How far from the middle of the meeting place the bots spread out, in meters</summary>
    private const float Spread = 7f;

    private static readonly TimeSpan s_lookInterval = TimeSpan.FromSeconds(2);

    private static int s_started;
    private static int s_arrived;
    private static int s_met;

    private readonly BotTraveller _traveller = new(bot) { IsInHurry = true, AvoidsRides = true };
    private uint _zoneGroup;
    private DateTime _until;
    private DateTime _nextLook;
    private bool _isThere;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For the bot list</summary>
    public static string Diagnostics => $"{s_started} went ahead to a zone, {s_arrived} got there, {s_met} met their player";

    /// <summary>True while the bot is on its way or waits for the player</summary>
    public bool IsActive => _zoneGroup != 0;

    /// <summary>
    /// Sends the bot ahead
    /// </summary>
    /// <param name="zoneGroup">The zone the player named, 0 for none</param>
    /// <returns>False when the bot should go with the player at once</returns>
    public bool Start(Character character, Character player, uint zoneGroup, DateTime now)
    {
        Stop();
        if (character.Transform.InstanceId != player.Transform.InstanceId
            || !BotGroupCallRules.GoesAhead(zoneGroup, ZoneGroupOf(player), character.GetDistanceTo(player), Config.GroupFinderRadius))
            return false;

        // Whoever is there already only has to wait
        var isThere = ZoneGroupOf(character) == zoneGroup;
        if (!isThere)
        {
            if (MeetingPlace(character, zoneGroup) is not { } place)
                return false;
            var spot = BotTravelRules.StandOff(character.Transform.World.Position, place, 2.5f + Random.Shared.NextSingle() * Spread);
            if (!_traveller.TravelTo(character, spot, now))
                return false;
        }

        bot.Mover.Stop();
        _zoneGroup = zoneGroup;
        _isThere = isThere;
        _until = now + TimeSpan.FromMinutes(Math.Max(1, Config.GroupCallTripMinutes));
        _nextLook = now + s_lookInterval;
        Interlocked.Increment(ref s_started);
        Logger.Info($"Bot {bot.Name} goes ahead to {BotChatter.ZoneName(zoneGroup)} for {player.Name}");
        return true;
    }

    /// <summary>
    /// Forgets the trip. What the bot does next is up to the caller.
    /// </summary>
    public void Stop()
    {
        _traveller.Cancel();
        _traveller.Reset();
        _zoneGroup = 0;
        _isThere = false;
    }

    /// <summary>
    /// Called on every decision tick on which the bot is in the player's group and not fighting
    /// </summary>
    /// <returns>True while the bot has not met the player</returns>
    public bool Update(Character character, DateTime now)
    {
        if (!IsActive)
            return false;

        if (now >= _nextLook)
        {
            _nextLook = now + s_lookInterval;
            var leader = bot.Social.Leader;
            var hasMet = leader != null && ZoneGroupOf(leader) == _zoneGroup;
            if (hasMet || leader == null || now >= _until)
            {
                if (hasMet)
                    Interlocked.Increment(ref s_met);
                return GoWithLeader();
            }
        }

        if (_isThere || _traveller.Update(character, now))
            return true;

        // Nobody waits for a bot that cannot get there
        if (!_traveller.Arrived)
            return GoWithLeader();

        _isThere = true;
        bot.Mover.Stop();
        Interlocked.Increment(ref s_arrived);
        bot.Social.Chatter.TellArrived(character, BotChatter.ZoneName(_zoneGroup), now);
        return true;
    }

    private bool GoWithLeader()
    {
        Stop();
        if (bot.Social.Leader != null)
            bot.Social.FollowLeader();
        return false;
    }

    private static uint ZoneGroupOf(Character character) => ZoneManager.Instance.GetZoneByKey(character.Transform.ZoneId)?.GroupId ?? 0;

    /// <summary>
    /// The place in a zone where bots of one side meet, the same for all of them. It is the one closest to the middle of the zone where
    /// no NPC of the other side stands.
    /// </summary>
    /// <returns>Null for a zone the bots know no way to, such as a dungeon</returns>
    private static Vector3? MeetingPlace(Character character, uint zoneGroup)
    {
        var world = character.ParentWorld;
        if (world == null || BotTravelGraph.Get(world) is not { } map)
            return null;

        bool IsSafe(BotTravelNode node) => !node.Points.Exists(point => point.FactionId != 0
            && FactionManager.Instance.GetFaction((FactionsEnum)point.FactionId) is { } owner && character.Faction?.GetRelationState(owner) == RelationState.Hostile);

        var places = map.Nodes.Where(node => BotBattleGrounds.ZoneGroupAt(world, node.Position) == zoneGroup && IsSafe(node)).Select(node => node.Position).ToList();
        if (places.Count == 0)
            return null;

        var middle = places.Aggregate(Vector3.Zero, (sum, place) => sum + place) / places.Count;
        return places.MinBy(place => BotTravelRules.Distance(place, middle));
    }
}
