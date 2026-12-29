using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotChatter"/> in which bots notice famous players, see <see cref="BotLegendLines"/>
/// </summary>
public partial class BotChatter
{
    /// <summary>How often bots next to a legend talk about it with each other and not to it, in percent</summary>
    private const int LegendWhisperingPercent = 50;

    /// <summary>How often a second bot joins in when one speaks to a legend, in percent</summary>
    private const int LegendSecondVoicePercent = 35;

    /// <summary>How often a bot that saw a legend tells its faction, in percent</summary>
    private const int LegendGossipPercent = 30;

    /// <summary>How often a bot answers a legend with awe and not the way it answers everybody, in percent</summary>
    private const int LegendAnswerPercent = 45;

    /// <summary>How long a bot that said something about a legend leaves it to others</summary>
    private static readonly TimeSpan s_legendAgainAfter = TimeSpan.FromMinutes(20);

    /// <summary>How long the faction hears nothing new about the same legend</summary>
    private static readonly TimeSpan s_legendGossipPause = TimeSpan.FromMinutes(20);

    /// <summary>When bots may react to each legend again, all bots together</summary>
    private static readonly Dictionary<uint, DateTime> s_nextLegendTalkAt = [];
    private static readonly Dictionary<uint, DateTime> s_nextLegendGossipAt = [];

    /// <summary>The legends online at the last count of players</summary>
    private static volatile List<Character> s_legends = [];
    private static int s_saidToLegends;

    private readonly Dictionary<uint, DateTime> _legendsMet = [];

    /// <summary>
    /// What a player is famous for in the eyes of a bot, null when it is nobody special. Somebody who hides is never recognized.
    /// </summary>
    /// <param name="observer">The bot, for which a member of its own guild is nothing special. Null to leave that out.</param>
    private static BotLegend? LegendOf(Character player, Character observer)
    {
        if (Config.ChatLegendIntervalSeconds <= 0 || player == null || IsHidden(player))
            return null;
        if (observer?.Expedition is { } own && own.Id == player.Expedition?.Id)
            return null;

        return BotLegendLines.Of(player.Expedition?.Name, Config.ChatLegendGameMasters && SCChatMessagePacket.HasGmTag(player), Config.ChatLegendGuilds, Random.Shared);
    }

    /// <summary>Whether a player does not want to be seen, as a game master who made itself invisible or somebody in stealth</summary>
    private static bool IsHidden(Character player) => player.Invisible || player.Buffs.HasEffectsMatchingCondition(buff => buff.Template.Stealth);

    private static void FindLegends(List<Character> players) => s_legends = players.Where(player => LegendOf(player, null) != null).ToList();

    /// <summary>
    /// The values for a line that is said to a player
    /// </summary>
    private Dictionary<string, string> SlotsFor(Character character, Character player)
    {
        var slots = Slots(character, player.Name);
        if (IsReadable(player.Expedition?.Name))
            slots["guild"] = player.Expedition.Name;
        return slots;
    }

    /// <summary>
    /// Has the bot react when a legend is near. Bots around the same legend take turns, or a whole town would shout at once.
    /// </summary>
    private void UpdateLegends(Character character, DateTime now)
    {
        var legends = s_legends;
        if (legends.Count == 0 || bot.Brain.Target != null)
            return;

        foreach (var player in legends)
        {
            if (!player.IsOnline || !CanHear(player, character, ChatType.White) || !CanHear(player, character, ChatType.Ally))
                continue;
            if (_legendsMet.TryGetValue(player.Id, out var metAt) && now - metAt < s_legendAgainAfter)
                continue;
            if (LegendOf(player, character) is not { } legend)
                continue;

            var random = Random.Shared;
            lock (s_lock)
            {
                if (s_nextLegendTalkAt.TryGetValue(player.Id, out var next) && now < next)
                    continue;
                s_nextLegendTalkAt[player.Id] = now + TimeSpan.FromSeconds(Config.ChatLegendIntervalSeconds * (0.5 + random.NextDouble()));
            }

            _legendsMet[player.Id] = now;
            _greeted[player.Id] = now;
            ReactToLegend(character, player, legend, now);
            return;
        }
    }

    private void ReactToLegend(Character character, Character player, BotLegend legend, DateTime now)
    {
        var random = Random.Shared;
        var talk = BotLegendLines.All[legend];
        var admirers = OnlineBots().Where(other => other != bot && other.Character is { } one && LegendOf(player, one) != null).ToList();
        var near = admirers.Where(other => CanHear(other.Character, character, ChatType.White)).ToList();
        var at = now + TimeSpan.FromSeconds(1 + random.NextDouble() * 2);

        if (near.Count > 0 && random.Next(100) < LegendWhisperingPercent)
        {
            Hold(at, ChatType.White, near, talk.Talk, LegendSlots(character, player));
        }
        else
        {
            SayToLegend(character, player, legend, at);
            if (random.Next(100) < LegendSecondVoicePercent && PickOne(near, ChatType.White) is { Character: { } second } other)
            {
                other.Social.Chatter._legendsMet[player.Id] = now;
                other.Social.Chatter.SayToLegend(second, player, legend, at + TimeSpan.FromSeconds(2 + random.NextDouble() * 4));
            }
        }

        Interlocked.Increment(ref s_saidToLegends);
        if (random.Next(100) >= LegendGossipPercent)
            return;

        lock (s_lock)
        {
            if (s_nextLegendGossipAt.TryGetValue(player.Id, out var next) && now < next)
                return;
            s_nextLegendGossipAt[player.Id] = now + s_legendGossipPause;
        }

        var faction = admirers.Where(other => CanHear(other.Character, character, ChatType.Ally)).ToList();
        Hold(now + TimeSpan.FromSeconds(random.Next(20, 60)), ChatType.Ally, faction, talk.Gossip, LegendSlots(character, player));
    }

    /// <summary>
    /// The values for a line about a legend. Whoever is spoken to in such a line is another bot.
    /// </summary>
    private Dictionary<string, string> LegendSlots(Character character, Character player)
    {
        var slots = SlotsFor(character, player);
        slots.Remove("name");
        slots["legend"] = player.Name;
        return slots;
    }

    private void SayToLegend(Character character, Character player, BotLegend legend, DateTime at)
    {
        if (BotChatLines.PickFresh(LegendGreeting(legend), SlotsFor(character, player), Random.Shared, s_memory) is not { } text)
            return;

        Schedule(at, ChatType.White, null, text);
        CountLine(ChatType.White);
    }

    private IReadOnlyList<string> LegendGreeting(BotLegend legend)
    {
        var talk = BotLegendLines.All[legend];
        return Persona is { } persona && Random.Shared.Next(100) < 45 ? talk.ByPersona[persona] : talk.Sighted;
    }

    /// <summary>
    /// What the bot answers a legend with
    /// </summary>
    /// <returns>Null when the sender is no legend or gets the same answer as everybody this time</returns>
    private IReadOnlyList<string> LegendAnswer(BotChatTopic topic, Character sender)
    {
        if (topic is BotChatTopic.Farewell or BotChatTopic.Thanks or BotChatTopic.Group || Random.Shared.Next(100) >= LegendAnswerPercent)
            return null;
        if (LegendOf(sender, bot.Character) is not { } legend)
            return null;

        var talk = BotLegendLines.All[legend];
        return topic switch
        {
            BotChatTopic.Greeting => LegendGreeting(legend),
            BotChatTopic.Question => talk.Asked,
            BotChatTopic.BotAccusation => talk.Accused,
            _ => talk.Spoke
        };
    }

    /// <summary>
    /// Has bots cheer in faction chat because a legend is back
    /// </summary>
    /// <returns>False when the player is no legend</returns>
    private static bool WelcomeLegend(Character player, List<Bot> bots, DateTime now)
    {
        if (LegendOf(player, null) is not { } legend)
            return false;

        var random = Random.Shared;
        var admirers = bots.Where(bot => LegendOf(player, bot.Character) != null).ToList();
        SayTo(player, admirers, random.Next(1, 4), ChatType.Ally, BotLegendLines.All[legend].Online, now + TimeSpan.FromSeconds(random.Next(8, 25)));
        return true;
    }
}
