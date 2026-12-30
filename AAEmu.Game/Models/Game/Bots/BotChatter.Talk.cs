using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotChatter"/> in which bots talk with each other and remember what to talk about
/// </summary>
public partial class BotChatter
{
    /// <summary>How many bots take part in a conversation at most</summary>
    private const int MostVoices = 4;

    /// <summary>How often a bot brings up something people of its kind like to talk about, in percent</summary>
    private const int OwnSubjectPercent = 30;

    /// <summary>How often one who was there answers to a story, in percent</summary>
    private const int WitnessPercent = 60;

    /// <summary>How often a bot nobody answered says something about that, in percent</summary>
    private const int NobodyAnsweredPercent = 12;

    /// <summary>How near bots have to be to have seen what happened, in meters</summary>
    private const float WitnessRadius = 50f;

    /// <summary>How long after its last fight a death still counts as lost to that monster</summary>
    private static readonly TimeSpan s_foeMemory = TimeSpan.FromSeconds(15);

    /// <summary>How long nobody tells another story of the same kind</summary>
    private static readonly TimeSpan s_storyPause = TimeSpan.FromMinutes(12);

    private static readonly BotPlayerMemory s_players = new();

    /// <summary>When a story of each kind was told last</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<BotStory, DateTime> s_toldAt = new();

    /// <summary>When the next conversation starts in each channel</summary>
    private static readonly Dictionary<ChatType, DateTime> s_nextTalkAt = [];

    private readonly BotChatDiary _diary = new();
    private readonly BotPartyTalk _party = new(bot);
    private DateTime _foughtAt;
    private BotPersona? _persona;

    /// <summary>What kind of person the bot is, null when all of them are the same</summary>
    private BotPersona? Persona => Config.ChatPersonalities ? _persona ??= BotPersonas.Of(bot.Name) : null;

    private BotChatVoice Voice => new(bot.Name, Persona);

    #region Memory

    /// <summary>
    /// Notes something the bot went through, so that it can tell others about it later
    /// </summary>
    /// <param name="foe">Who the bot fought</param>
    /// <param name="what">What it is about, such as the thing that was made or bought</param>
    /// <param name="price">What it cost, in copper</param>
    public void Note(Character character, BotStory kind, string foe = null, string what = null, long price = 0)
    {
        if (!Config.Chatter || Config.ChatStoryPercent <= 0)
            return;

        try
        {
            var facts = new Dictionary<string, string>(StringComparer.Ordinal);
            if (IsReadable(foe))
                facts["foe"] = foe;
            if (IsReadable(what))
                facts["what"] = what;
            if (price > 0)
                facts["price"] = BotChatLines.FormatPrice(price);
            if (ZoneName(GroupOf(character)) is { Length: > 0 } where)
                facts["where"] = where;

            List<string> witnesses = [];
            if (kind is BotStory.Died or BotStory.PlayerKilled or BotStory.KilledByPlayer or BotStory.BossDown or BotStory.DungeonCleared or BotStory.DuelWon or BotStory.DuelLost)
                witnesses = WorldManager.GetAround<Character>(character, WitnessRadius).Where(other => other != character && BotManager.IsBot(other)).Select(other => other.Name).Take(8).ToList();
            _diary.Note(new BotStoryEntry(kind, DateTime.UtcNow, facts, witnesses));
        }
        catch (Exception e)
        {
            Logger.Debug(e, "Could not note a story");
        }
    }

    /// <summary>
    /// Notes what the bot and a player did together
    /// </summary>
    public void Met(Character character, Character player, BotBond bond)
    {
        if (Config.ChatRememberPlayers && player != null && !BotManager.IsBot(player))
            s_players.Met(character.Id, player.Id, bond, DateTime.UtcNow);
    }

    private static BotBond? BondOf(Bot bot, Character player) =>
        Config.ChatRememberPlayers && bot.Character is { } character ? s_players.BondOf(character.Id, player.Id) : null;

    /// <summary>
    /// How the bot greets a player, by what they did together or else by what kind of person it is
    /// </summary>
    private IReadOnlyList<string> GreetingFor(Character player, IReadOnlyList<string> usual)
    {
        var random = Random.Shared;
        if (BondOf(bot, player) is { } bond && random.Next(100) < 75)
            return BotStoryLines.Greet[bond];
        return Persona is { } persona && random.Next(100) < 45 ? BotPersonaLines.All[persona].Greet : usual;
    }

    /// <summary>
    /// Looks for players who are back after a break or gained a level, and has a bot that saw it say something
    /// </summary>
    private static void WatchPlayers(List<Character> players, DateTime now)
    {
        if (!Config.Chatter || !Config.ChatRememberPlayers)
            return;

        var random = Random.Shared;
        foreach (var (playerId, news) in s_players.Look(players.Select(player => (player.Id, (int)player.Level)), now))
        {
            var player = players.Find(one => one.Id == playerId);
            var bots = OnlineBots().Where(bot => CanHear(bot.Character, player, ChatType.Ally)).ToList();
            if (news == BotPlayerNews.CameBack)
            {
                if (WelcomeLegend(player, bots, now))
                    continue;

                // Whoever knows the player says something, a stranger only now and then
                var friends = bots.Where(bot => BondOf(bot, player) != null).ToList();
                if (random.Next(100) < (friends.Count > 0 ? 80 : 20))
                    SayTo(player, friends.Count > 0 ? friends : bots, random.Next(1, 3), ChatType.Ally, BotStoryLines.WelcomeBack, now + TimeSpan.FromSeconds(random.Next(8, 25)));
                continue;
            }

            var type = TeamManager.Instance.GetActiveTeamByUnit(player.Id) is { IsParty: true } ? ChatType.Party : ChatType.White;
            var near = bots.Where(bot => CanHear(bot.Character, player, type)).ToList();
            if (near.Count > 0 && random.Next(100) < 80)
                SayTo(player, near, random.Next(1, 3), type, BotStoryLines.Congratulate, now);
        }
    }

    private static void SayTo(Character player, List<Bot> speakers, int count, ChatType type, IReadOnlyList<string> lines, DateTime from)
    {
        var random = Random.Shared;
        foreach (var speaker in BotChatLines.Shuffled(speakers, random).Take(count))
        {
            if (speaker.Character is not { } character)
                continue;

            var chatter = speaker.Social.Chatter;
            var slots = chatter.SlotsFor(character, player);
            slots["newlevel"] = player.Level.ToString();
            from += TimeSpan.FromSeconds(1.5 + random.NextDouble() * 4);
            if (BotChatLines.PickFresh(lines, slots, random, s_memory) is not { } text)
                continue;
            chatter.Schedule(from, type, null, text);
            CountLine(type);
        }
    }

    #endregion

    #region Conversations

    /// <summary>
    /// All bots together start a conversation in a channel every so often. Whichever bot's turn it is when the time comes
    /// looks for some that a player can hear.
    /// </summary>
    private static void UpdateChannels(DateTime now)
    {
        TalkIn(ChatType.Ally, Math.Max(10, Config.ChatWorldIntervalSeconds), now);
        TalkIn(ChatType.Trade, Config.ChatTradeIntervalSeconds, now);
        TalkIn(ChatType.GroupFind, Config.ChatGroupFindIntervalSeconds, now);
    }

    private static void TalkIn(ChatType channel, int interval, DateTime now)
    {
        if (interval <= 0)
            return;

        var random = Random.Shared;
        lock (s_lock)
        {
            var isKnown = s_nextTalkAt.TryGetValue(channel, out var next);
            if (isKnown && now < next)
                return;

            s_nextTalkAt[channel] = now + (isKnown ? NextTalk(interval, now) : TimeSpan.FromSeconds(random.Next(10, Math.Max(11, interval))));
            if (!isKnown)
                return;
        }

        var players = WorldManager.Instance.GetAllCharacters().Where(player => !BotManager.IsBot(player) && player.IsOnline).ToList();
        if (players.Count == 0)
            return;

        // One in four conversations is a shout in a player's zone, the rest go to the whole faction
        var type = channel == ChatType.Ally && random.Next(4) == 0 ? ChatType.Shout : channel;
        var player = players[random.Next(players.Count)];
        var circle = OnlineBots().Where(bot => CanHear(bot.Character, player, type)).ToList();
        if (type == ChatType.Ally && random.Next(100) < Config.ChatGossipPercent && Gossip(now, circle))
            return;
        Converse(now, type, circle, type == ChatType.Shout ? BotChatLines.Zone : BotChatLines.World);
    }

    /// <summary>
    /// The time until the next conversation, by the hour of the day and by how much is going on
    /// </summary>
    internal static TimeSpan NextTalk(int interval, DateTime now) =>
        BotChatRhythm.Next(interval, BotChatRhythm.Factor(now, DateTime.Now, Config.ChatDailyRhythm), Random.Shared);

    /// <summary>
    /// Has some bots of a circle talk with each other. It is about what one of them went through, a conversation that is
    /// written out, something the speaker cares about or any other subject.
    /// </summary>
    /// <param name="circle">Bots that all hear each other in the channel</param>
    /// <param name="aboutTheGame">What bots talk about in this channel when it is about the game</param>
    /// <param name="facts">Values the lines can mention on top of what the speaker knows by itself</param>
    /// <param name="speaker">Who starts, one of them when it does not matter</param>
    /// <returns>False when nobody had anything to say</returns>
    public static bool Converse(DateTime now, ChatType type, List<Bot> circle, IReadOnlyList<BotChatThread> aboutTheGame,
        IReadOnlyDictionary<string, string> facts = null, Bot speaker = null)
    {
        var random = Random.Shared;
        var present = circle.Where(bot => bot.IsOnline && !bot.IsLeaving && bot.Character is { IsDead: false } && !bot.Social.Chatter.IsFocused).ToList();

        bool MayTell(BotStory kind) => !s_toldAt.TryGetValue(kind, out var toldAt) || now - toldAt >= s_storyPause;

        // Offers and calls for a group are nothing to tell stories between
        var isMarket = type is ChatType.Trade or ChatType.GroupFind;
        BotStoryEntry story = null;
        if (!isMarket && random.Next(100) < Config.ChatStoryPercent)
        {
            var tellers = present.Where(bot => (speaker == null || bot == speaker) && bot.Social.Chatter._diary.HasStory(now, MayTell)).ToList();
            if (PickOne(tellers, type) is { } teller)
            {
                speaker = teller;
                story = teller.Social.Chatter._diary.Take(now, random, MayTell);
                if (story != null)
                    s_toldAt[story.Kind] = now;
            }
        }

        speaker ??= PickOne(present, type);
        if (speaker?.Character is not { } character)
            return false;

        var chatter = speaker.Social.Chatter;
        var others = present.Where(bot => bot != speaker).ToList();
        var slots = chatter.Slots(character, null, type == ChatType.White);
        foreach (var (key, value) in facts ?? new Dictionary<string, string>())
            slots[key] = value;

        if (story != null)
        {
            foreach (var (key, value) in story.Facts)
                slots[key] = value;
            slots["ago"] = BotChatDiary.Ago(now - story.At);
            return chatter.Hold(now, type, others, BotStoryLines.Told[story.Kind], slots, story.Witnesses);
        }

        if (isMarket || (Config.ChatBanterPercent > 0 && random.Next(100) < Config.ChatDialoguePercent))
        {
            var cast = new List<Bot> { speaker };
            cast.AddRange(PickSome(others, type, MostVoices - 1));
            var turns = BotConversation.Play(BotDialogueLines.For(type), cast.Select(bot => bot.Social.Chatter.Voice).ToList(), slots, random, s_memory, !isMarket);
            if (turns != null)
                Perform(now, type, cast, turns);
            if (turns != null || isMarket)
                return turns != null;
        }

        var threads = chatter.Persona is { } persona && random.Next(100) < OwnSubjectPercent ? BotPersonaLines.All[persona].Openers : PickSubject(aboutTheGame);
        return chatter.Hold(now, type, others, threads, slots);
    }

    /// <summary>
    /// Has the bot start a conversation about something given, and others that can hear it answer
    /// </summary>
    /// <param name="now">When the first line is said</param>
    /// <param name="facts">Values the lines can mention on top of what the bot knows by itself, such as where a rift is</param>
    /// <returns>False when no conversation fits</returns>
    public bool StartTalk(DateTime now, ChatType type, Character character, List<Bot> online, IReadOnlyList<BotChatThread> threads,
        IReadOnlyDictionary<string, string> facts = null)
    {
        if (IsFocused)
            return false;

        var slots = Slots(character, null);
        foreach (var (key, value) in facts ?? new Dictionary<string, string>())
            slots[key] = value;
        return Hold(now, type, online.Where(other => other != bot && CanHear(other.Character, character, type) && !other.Social.Chatter.IsFocused).ToList(), threads, slots);
    }

    /// <summary>
    /// Says the first line of a conversation and has some of the others go on with it
    /// </summary>
    /// <param name="witnesses">Names of those who know what it is about, they answer first</param>
    /// <param name="witnessLines">What they answer. With it one of them always does, without it now and then one who was there.</param>
    private bool Hold(DateTime now, ChatType type, List<Bot> others, IReadOnlyList<BotChatThread> threads, Dictionary<string, string> slots,
        IReadOnlyList<string> witnesses = null, IReadOnlyList<string> witnessLines = null)
    {
        var random = Random.Shared;
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        var thread = BotChatLines.PickThread(threads, slots, random, s_memory, out var opener, words);
        if (thread == null)
            return false;

        Schedule(now, type, null, opener);
        CountLine(type);
        if (others.Count == 0)
            return true;

        var isConcerned = witnessLines != null && witnesses is { Count: > 0 };
        if (random.Next(100) >= Config.ChatBanterPercent && !(isConcerned && Config.ChatBanterPercent > 0))
        {
            if (Config.ChatBanterPercent > 0 && random.Next(100) < NobodyAnsweredPercent)
                Speak(now + TimeSpan.FromSeconds(random.Next(40, 90)), type, BotPersonaLines.NobodyAnswered, slots, 0, 5);
            return true;
        }

        var cast = new List<Bot> { bot };
        var witness = witnesses is { Count: > 0 } && (isConcerned || random.Next(100) < WitnessPercent)
            ? PickOne(others.Where(other => witnesses.Contains(other.Name)).ToList(), type)
            : null;
        if (witness != null)
            cast.Add(witness);
        cast.AddRange(PickSome(others.Where(other => other != witness).ToList(), type, MostVoices - cast.Count));

        Perform(now, type, cast, BotConversation.Answer(thread, cast.Select(other => other.Social.Chatter.Voice).ToList(), slots, random, s_memory,
            witness != null ? witnessLines ?? BotStoryLines.Witness : null, words));
        return true;
    }

    private static void Perform(DateTime now, ChatType type, List<Bot> cast, List<BotChatTurn> turns)
    {
        foreach (var turn in turns)
        {
            cast[turn.Voice].Social.Chatter.Schedule(now + TimeSpan.FromSeconds(turn.At), type, null, turn.Text);
            CountLine(type);
        }
    }

    private static Bot PickOne(List<Bot> bots, ChatType type) => PickSome(bots, type, 1).FirstOrDefault();

    /// <summary>
    /// Picks different bots, the talkative ones more often
    /// </summary>
    private static List<Bot> PickSome(List<Bot> bots, ChatType type, int count)
    {
        var left = bots.ToList();
        var picked = new List<Bot>();
        while (picked.Count < count && left.Count > 0)
        {
            var index = BotPersonas.Pick(left.Select(bot => bot.Social.Chatter.Persona).ToList(), type, Random.Shared);
            picked.Add(left[index]);
            left.RemoveAt(index);
        }

        return picked;
    }

    #endregion

    /// <summary>
    /// Has the bot say one of some lines within a few seconds
    /// </summary>
    /// <param name="slots">Values the lines can mention, such as who it is about</param>
    internal void Remark(DateTime now, ChatType type, IReadOnlyList<string> lines, Dictionary<string, string> slots)
    {
        var text = BotChatLines.PickFresh(lines, slots, Random.Shared, s_memory);
        if (text == null)
            return;

        Schedule(now + TimeSpan.FromSeconds(0.7 + Random.Shared.NextDouble() * 1.8), type, null, text, isToThePoint: true);
        CountLine(type);
    }

    /// <summary>The bot is about to roll for something</summary>
    internal void OnRoll(Character character) => _party.Rolls(character, DateTime.UtcNow);

    /// <summary>
    /// The part of the day in the game
    /// </summary>
    internal static string HourName(float hour) => hour switch
    {
        < 5 => "night",
        < 11 => "morning",
        < 18 => "afternoon",
        < 22 => "evening",
        _ => "night"
    };

    /// <summary>
    /// The name of somebody peaceful who stands next to the bot
    /// </summary>
    private static string NameNearby(Character character)
    {
        var npcs = WorldManager.GetAround<NPChar.Npc>(character, 15f)
            .Where(npc => !npc.IsDead && character.GetRelationStateTo(npc) != Faction.RelationState.Hostile).ToList();
        if (npcs.Count == 0)
            return null;

        var name = LocalizationManager.Instance.Get("npcs", "name", npcs[Random.Shared.Next(npcs.Count)].TemplateId);
        return IsReadable(name) ? name : null;
    }

    /// <summary>Some names of the game data were never translated</summary>
    private static bool IsReadable(string name) =>
        !string.IsNullOrWhiteSpace(name) && !name.Contains("TRANSLATE", StringComparison.OrdinalIgnoreCase) && name.All(c => c is >= ' ' and <= '~');

    /// <summary>The group of zones somebody is in. Shouts, trade and group search reach all of it.</summary>
    private static uint GroupOf(Character character) => ZoneManager.Instance.GetZoneByKey(character.Transform.ZoneId)?.GroupId ?? 0;

    /// <param name="sameParty">Whether they also have to be in the same party of a raid</param>
    private static bool AreTogether(Character one, Character other, bool sameParty)
    {
        var team = TeamManager.Instance.GetActiveTeamByUnit(one.Id);
        if (team == null || team.Id != TeamManager.Instance.GetActiveTeamByUnit(other.Id)?.Id)
            return false;
        return !sameParty || Team.Team.GetParty(team.GetIndex(one.Id)) == Team.Team.GetParty(team.GetIndex(other.Id));
    }
}
