using System.Collections.Concurrent;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotChatter"/> in which bots talk about each other and about guilds, see <see cref="BotGossipLines"/>.
/// Nothing bad is ever said about a player or a guild with players in it.
/// </summary>
public partial class BotChatter
{
    /// <summary>How often it is about a guild and not about somebody, in percent</summary>
    private const int GossipGuildPercent = 35;

    /// <summary>How often a bot brings up what somebody did lately when it knows something, in percent</summary>
    private const int GossipDeedPercent = 70;

    /// <summary>How often the one it is about has something to say to it, in percent</summary>
    private const int GossipAnswerPercent = 55;

    /// <summary>How long nobody talks about the same bot or guild again</summary>
    private static readonly TimeSpan s_gossipPause = TimeSpan.FromMinutes(25);

    private static readonly ConcurrentDictionary<string, DateTime> s_gossipedAt = new();
    private static int s_gossip;

    /// <summary>
    /// Has a bot tell its faction what it thinks of another bot or of a guild. The one it is about often answers.
    /// </summary>
    /// <param name="circle">The bots of the faction</param>
    /// <returns>False when there is nobody to talk about</returns>
    private static bool Gossip(DateTime now, List<Bot> circle)
    {
        var random = Random.Shared;
        var present = circle.Where(one => one.IsOnline && !one.IsLeaving && one.Character is { IsDead: false }).ToList();
        if (PickOne(present, ChatType.Ally) is not { Character: { } character } speaker)
            return false;

        var chatter = speaker.Social.Chatter;
        var others = present.Where(one => one != speaker).ToList();
        return random.Next(100) < GossipGuildPercent
            ? chatter.GossipAboutGuild(now, character, others) || chatter.GossipAboutBot(now, character, others)
            : chatter.GossipAboutBot(now, character, others);
    }

    private static bool WasGossipedAbout(string subject, DateTime now) => s_gossipedAt.TryGetValue(subject, out var at) && now - at < s_gossipPause;

    private bool GossipAboutBot(DateTime now, Character character, List<Bot> others)
    {
        var random = Random.Shared;
        var subjects = others.Where(other => !WasGossipedAbout(other.Name, now)).ToList();
        if (subjects.Count == 0)
            return false;

        // Whoever did something lately comes up more often
        var known = subjects.Where(other => other.Social.Chatter.DeedToTell(now, random) != null).ToList();
        var subject = known.Count > 0 && random.Next(100) < GossipDeedPercent ? known[random.Next(known.Count)] : subjects[random.Next(subjects.Count)];
        var isGuildmate = character.Expedition is { } own && own.Id == subject.Character?.Expedition?.Id;
        var likes = isGuildmate || BotGossipLines.Likes(bot.Name, subject.Name, Config.ChatGossipNegativePercent);

        var slots = Slots(character, null);
        slots["who"] = subject.Name;
        IReadOnlyList<BotChatThread> threads = null;
        if (random.Next(100) < GossipDeedPercent && subject.Social.Chatter.DeedToTell(now, random) is { } deed)
        {
            foreach (var (key, value) in deed.Facts)
                slots[key] = value;
            slots["ago"] = BotChatDiary.Ago(now - deed.At);
            threads = BotGossipLines.Deeds[deed.Kind].Of(likes);
        }

        return Tell(now, character, others, threads ?? BotGossipLines.Somebody.Of(likes), slots, subject.Name, [subject],
            likes ? BotGossipLines.SelfPraised : BotGossipLines.SelfBlamed);
    }

    private bool GossipAboutGuild(DateTime now, Character character, List<Bot> others)
    {
        var random = Random.Shared;
        var guilds = others.Select(other => other.Character?.Expedition)
            .Concat(s_onlinePlayers.Where(player => CanHear(player, character, ChatType.Ally) && !IsHidden(player)).Select(player => player.Expedition))
            .Where(guild => guild != null && IsReadable(guild.Name) && !WasGossipedAbout(guild.Name, now))
            .DistinctBy(guild => guild.Id).ToList();
        if (guilds.Count == 0)
            return false;

        // A guild has one opinion of another guild
        var guild = guilds[random.Next(guilds.Count)];
        var own = character.Expedition;
        var likes = own?.Id == guild.Id || !IsAllBots(guild) || BotGossipLines.Likes(own?.Name ?? bot.Name, guild.Name, Config.ChatGossipNegativePercent);

        var slots = Slots(character, null);
        slots["club"] = guild.Name;
        return Tell(now, character, others, BotGossipLines.Guild.Of(likes), slots, guild.Name, others.Where(other => other.Character?.Expedition?.Id == guild.Id).ToList(),
            likes ? BotGossipLines.MemberPraised : BotGossipLines.MemberBlamed);
    }

    /// <param name="concerned">Who it is about. They answer for themselves or stay out of it.</param>
    private bool Tell(DateTime now, Character character, List<Bot> others, IReadOnlyList<BotChatThread> threads, Dictionary<string, string> slots,
        string subject, List<Bot> concerned, IReadOnlyList<string> theirAnswers)
    {
        // A member that speaks well of its own guild has nobody to answer to
        var answers = concerned.Count > 0 && Random.Shared.Next(100) < GossipAnswerPercent ? concerned[Random.Shared.Next(concerned.Count)] : null;
        var circle = others.Where(other => other == answers || !concerned.Contains(other)).ToList();
        if (!Hold(now, ChatType.Ally, circle, threads, slots, answers == null ? null : [answers.Name], theirAnswers))
            return false;

        s_gossipedAt[subject] = now;
        foreach (var (old, at) in s_gossipedAt)
        {
            if (now - at > s_gossipPause)
                s_gossipedAt.TryRemove(old, out _);
        }

        Interlocked.Increment(ref s_gossip);
        return true;
    }

    /// <summary>
    /// Something others can say about this bot, null when it did nothing worth it lately
    /// </summary>
    private BotStoryEntry DeedToTell(DateTime now, Random random)
    {
        var deeds = _diary.Recent(now).Where(entry => BotGossipLines.Deeds.ContainsKey(entry.Kind)).ToList();
        return deeds.Count == 0 ? null : deeds[random.Next(deeds.Count)];
    }

    /// <summary>
    /// Whether no player is a member of a guild
    /// </summary>
    private static bool IsAllBots(Expedition guild)
    {
        try
        {
            return guild.Members.ToArray().All(member => BotManager.IsBotAccount(NameManager.Instance.GetCharacterAccount(member.CharacterId)));
        }
        catch (Exception e)
        {
            // The list belongs to the server and can change while it is read
            Logger.Debug(e, "Could not look up the members of a guild");
            return false;
        }
    }
}
