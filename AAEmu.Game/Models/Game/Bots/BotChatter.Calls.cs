using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotChatter"/> in which bots whisper a player who calls for a group, see <see cref="BotGroupCallRules"/>
/// </summary>
public partial class BotChatter
{
    /// <summary>How often a bot says in party chat that it has arrived, in percent. All of them would be too much.</summary>
    private const int ArrivedPercent = 40;

    private static readonly Lazy<IReadOnlyList<BotCallZone>> s_callZones = new(LoadCallZones);
    private static int s_playerCalls;
    private static int s_volunteers;

    private static string CallDiagnostics => $"{s_playerCalls} calls of players, {s_volunteers} bots whispered";

    private static IReadOnlyList<BotCallZone> LoadCallZones()
    {
        return ZoneManager.Instance.GetZoneGroups()
            .Select(group => new BotCallZone(group.Id, ZoneName(group.Id), group.Name.StartsWith("instance_", StringComparison.OrdinalIgnoreCase)))
            .Where(zone => !string.IsNullOrWhiteSpace(zone.Name) && !zone.Name.Contains("DO NOT TRANSLATE", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Hands a call for a group to a bot elsewhere when no bot is in the zone the channel reaches
    /// </summary>
    public static void PassOn(Character sender, SCChatMessagePacket line)
    {
        if (!Config.Enabled || !Config.Chatter || !Config.GroupFinder || sender == null || BotManager.IsBot(sender))
            return;

        var bots = OnlineBots();
        if (bots.Exists(other => CanHear(other.Character, sender, ChatType.GroupFind)))
            return;

        bots.Find(other => other.Character is { IsDead: false } one && one.Faction?.MotherId == sender.Faction?.MotherId)?.Social.Receive(line);
    }

    /// <summary>
    /// Has bots whisper a player who calls for a group, as many as there is room for
    /// </summary>
    /// <returns>False when nobody has time</returns>
    private static bool Volunteer(Character sender, BotGroupCall call, DateTime now)
    {
        if (!Config.GroupFinder || !Config.AcceptPartyInvites)
            return false;

        var team = TeamManager.Instance.GetActiveTeamByUnit(sender.Id);
        var count = BotGroupCallRules.Wanted(call, team?.MembersCount() ?? 0, team is { IsParty: false }, Config.GroupCallAnswers);
        if (count == 0)
            return false;

        var faction = sender.Faction?.MotherId ?? 0;
        var free = new List<(Bot Bot, Character Character)>();
        foreach (var other in OnlineBots())
        {
            if (other.Character is { } one && one.Transform.InstanceId == sender.Transform.InstanceId && (one.Faction?.MotherId ?? 0) == faction
                && !other.Social.Chatter.AwaitsInvite && !BotGroups.IsGathering(other) && other.Brain.HasTimeForCall && other.Social.CanAnswerGroupCall(one, sender))
                free.Add((other, one));
        }

        var there = new HashSet<BotRole>();
        foreach (var member in team?.Members ?? [])
        {
            if (member?.Character is { IsOnline: true } one)
                there.Add(BotParty.RoleOf(one));
        }

        var picked = BotGroupCallRules.Pick(free.ConvertAll(entry => (entry.Bot.Party.Role(entry.Character), (int)entry.Character.Level, Distance(entry.Character, sender))),
            sender.Level, call.Roles, there, count).ConvertAll(index => free[index]);
        if (picked.Count == 0)
            return false;

        Interlocked.Increment(ref s_playerCalls);
        Logger.Info($"{sender.Name} calls for a group ({call.Activity}, {call.Zone?.Name ?? "no zone"}), {picked.Count} of {free.Count} free bots answer");

        // One that is close walks over, the others come when they are invited
        var nearest = picked.MinBy(entry => Distance(entry.Character, sender));
        if (Distance(nearest.Character, sender) <= Config.GroupFinderRadius)
            nearest.Bot.Social.AnswerGroupCall(sender, now, true);

        var delay = 2 + Random.Shared.NextDouble() * 3;
        foreach (var (other, one) in picked)
        {
            other.Social.Chatter.OfferToJoin(one, sender, call, now + TimeSpan.FromSeconds(delay));
            delay += 1.5 + Random.Shared.NextDouble() * 3;
        }

        return true;
    }

    private void OfferToJoin(Character character, Character player, BotGroupCall call, DateTime at)
    {
        var until = at + TimeSpan.FromSeconds(Math.Max(30, Config.GroupCallWaitSeconds));
        _awaitsInviteUntil = until;
        bot.Social.Promise(player, call, until);

        var slots = SlotsFor(character, player);
        slots["role"] = RoleName(bot.Party.Role(character));
        if (call.Zone != null)
            slots["where"] = call.Zone.Name;
        var lines = call.Activity == BotGroupActivity.Pvp ? BotMarketLines.VolunteerPvp : BotMarketLines.Volunteer;
        Schedule(at, ChatType.Whisper, player.Name, BotChatLines.PickFresh(lines, slots, Random.Shared, s_memory), isToThePoint: true);
        Interlocked.Increment(ref s_saidReplies);
        Interlocked.Increment(ref s_volunteers);
    }

    /// <summary>
    /// Has the bot tell its group that it waits in the zone they are going to
    /// </summary>
    internal void TellArrived(Character character, string zone, DateTime now)
    {
        if (Random.Shared.Next(100) >= ArrivedPercent || TeamManager.Instance.GetActiveTeamByUnit(character.Id) is not { } team)
            return;

        var slots = Slots(character, null);
        slots["where"] = zone;
        Speak(now, team.IsParty ? ChatType.Party : ChatType.Raid, BotMarketLines.Waiting, slots, 1, 6, isToThePoint: true);
    }
}
