using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.NPChar;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Makes a bot talk: out loud when a player is near, in the faction and zone channels now and then, and back to
/// players who say something. What is said comes from <see cref="BotChatLines"/>. Bots stay quiet while no
/// player is online, there would be nobody to read it.
/// </summary>
public partial class BotChatter(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>How far a bot's say reaches for our purposes, and how near a player has to be for a bot to talk, in meters</summary>
    private const float LocalRadius = 35f;

    /// <summary>How many of the last subjects are left out when a conversation is not about the game</summary>
    private const int RecentSubjects = 4;

    /// <summary>How often a remark near a player starts a conversation with the bots around, in percent</summary>
    private const int LocalTalkPercent = 35;

    /// <summary>How often a remark near a player is about the war or the rift around them, in percent</summary>
    private const int EventMutterPercent = 40;

    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_minGap = TimeSpan.FromSeconds(3);

    /// <summary>The second part of a sentence follows faster than a new one</summary>
    private static readonly TimeSpan s_partGap = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_playerCountInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan s_greetAgainAfter = TimeSpan.FromMinutes(15);
    // An invite to everyone around reaches many bots at once, a few whispers are enough then
    private static readonly BotRefusalLimit s_refusals = new(3, TimeSpan.FromSeconds(10));
    private static readonly TimeSpan s_sameLineWindow = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan s_replyGap = TimeSpan.FromSeconds(3);

    private static readonly object s_lock = new();
    private static readonly BotChatMemory s_memory = new();
    private static readonly Queue<IReadOnlyList<BotChatThread>> s_recentSubjects = new();
    private static readonly Dictionary<(uint Sender, string Message), DateTime> s_heard = [];
    private static DateTime s_nextReplyAt;
    private static DateTime s_playersCountedAt;
    private static int s_playersOnline;

    /// <summary>The players online at the last count</summary>
    private static volatile List<Character> s_onlinePlayers = [];
    private static int s_saidLocal;
    private static int s_saidWorld;
    private static int s_saidReplies;

    /// <summary>A line the bot is about to say</summary>
    /// <param name="IsExact">Whether every word has to be right, as in an answer from the game data</param>
    /// <param name="IsTyped">Whether it is the rest of a line that was typed already</param>
    /// <param name="IsToThePoint">Whether it is about what the bot does and no small talk, a bot in a group with a player says nothing else</param>
    private readonly record struct PendingLine(DateTime At, ChatType Type, string Target, string Text, bool IsExact, bool IsTyped, bool IsToThePoint);

    private readonly object _lock = new();
    private readonly List<PendingLine> _pending = [];
    private readonly Dictionary<uint, DateTime> _greeted = [];
    private DateTime _nextCheck;
    private DateTime _nextLocalAt;
    private DateTime _lastSaidAt;
    private int _lastLevel = -1;
    private int _lastQuestsDone;
    private bool _wasDead;
    private string _lastMob;
    private Npc _lastTarget;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>Lines said since the server started, for the bot list</summary>
    public static string Diagnostics => $"{s_saidLocal} said nearby, {s_saidWorld} in channels, {s_saidReplies} answers to players, {s_saidToLegends} reactions to legends, {s_saidInGroup} about the task of a player's group, {MarketDiagnostics}, {CallDiagnostics}, {BotRally.Diagnostics}, {s_gossip} times gossip, {BotWorldNews.Diagnostics}";

    /// <summary>
    /// Forgets everything, for when the bot leaves the world
    /// </summary>
    public void Reset()
    {
        lock (_lock)
            _pending.Clear();
        _greeted.Clear();
        _legendsMet.Clear();
        _lastLevel = -1;
        _lastQuestsDone = 0;
        _wasDead = false;
        _lastMob = null;
        _lastTarget = null;
        _nextLocalAt = default;
        _foughtAt = default;
        _wish = null;
        _nextWishAt = default;
        _nextAskAt = default;
        _awaitsInviteUntil = default;
        _diary.Clear();
        _party.Reset();
    }

    /// <summary>
    /// Has the bot say something out loud about what just happened to it
    /// </summary>
    /// <param name="what">What happened</param>
    /// <param name="otherName">The player it happened with, for lines that address someone</param>
    /// <param name="chancePercent">How often the bot bothers to say something</param>
    /// <param name="type">Where it says it, out loud when nothing else is asked for</param>
    public void React(Character character, BotChatEvent what, string otherName, int chancePercent, ChatType type = ChatType.White)
    {
        if (!Config.Chatter || !Config.ChatEvents || Random.Shared.Next(100) >= chancePercent)
            return;
        if (!BotChatLines.Events.TryGetValue(what, out var lines))
            return;

        // The group is newer than the last look at who is in one
        if (what == BotChatEvent.PartyJoined)
            ForgetCompany();

        var isFocused = IsFocused;
        if (isFocused && !BotPartyFocusRules.MaySpeakOf(what))
            return;

        var slots = isFocused ? FocusedSlots(character, otherName) : Slots(character, otherName);
        if (isFocused && what == BotChatEvent.PartyJoined)
            (lines, type) = (BotPartyFocusLines.Joined, ChatType.Party);

        // Not checked against what was said lately: "gg" after every duel is exactly what players do
        var text = BotChatLines.Pick(lines, slots, Random.Shared);
        if (text == null)
            return;

        Schedule(DateTime.UtcNow + TimeSpan.FromSeconds(1 + Random.Shared.NextDouble() * 2.5), type, null, text, isToThePoint: BotPartyFocusRules.MaySpeakOf(what));
        Interlocked.Increment(ref s_saidLocal);
    }

    /// <summary>
    /// Has the bot say something in faction chat about an arrest, a trial or a jail sentence
    /// </summary>
    /// <param name="defendant">Who the trial is about</param>
    /// <param name="minutes">The jail time, 0 when there is none to speak of</param>
    public void SayAboutTrial(Character character, BotTrialChat what, string defendant, int minutes, int minDelay, int maxDelay)
    {
        if (!Config.Chatter || !Config.TrialChat || !BotJusticeLines.Lines.TryGetValue(what, out var lines))
            return;

        var slots = Slots(character, defendant);
        if (!string.IsNullOrWhiteSpace(defendant))
            slots["name"] = defendant;
        if (minutes > 0)
            slots["minutes"] = minutes.ToString();

        // Not checked against what was said lately: a faction chat full of "GUILTY" is what a trial sounds like
        var text = BotChatLines.Pick(lines, slots, Random.Shared);
        if (text == null)
            return;

        Schedule(DateTime.UtcNow + TimeSpan.FromSeconds(Random.Shared.Next(minDelay, maxDelay + 1)), ChatType.Ally, null, text);
        Interlocked.Increment(ref s_saidWorld);
    }

    /// <summary>Whether a player is online who could read what bots say</summary>
    internal static bool HasReaders(DateTime now) => PlayersOnline(now) > 0;

    /// <summary>
    /// Has the bot write in trial chat, which only works while it takes part in a trial
    /// </summary>
    public void SayInCourt(string text, DateTime at)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        Schedule(at, ChatType.Judge, null, text, isToThePoint: true);
        Interlocked.Increment(ref s_saidWorld);
    }

    /// <summary>
    /// Has the bot say a line at a later moment, the way a person needs a few seconds to type
    /// </summary>
    /// <param name="isExact">Whether every word has to be right, no typing mistakes then</param>
    /// <param name="isToThePoint">Whether it is about what the bot does. Everything else is left out in a group with a player.</param>
    public void Schedule(DateTime at, ChatType type, string target, string text, bool isExact = false, bool isToThePoint = false)
    {
        if (string.IsNullOrWhiteSpace(text) || (!isToThePoint && IsFocused))
            return;

        lock (_lock)
        {
            if (_pending.Count < 6)
                _pending.Add(new PendingLine(at, type, target, text, isExact, false, isToThePoint));
        }
    }

    /// <summary>
    /// Whispers a player why the bot does not join the party
    /// </summary>
    /// <param name="mismatch">The player in the party whose level is too far off, can be the inviter</param>
    public void RefuseInvite(Character character, Character inviter, Character mismatch)
    {
        var now = DateTime.UtcNow;
        if (!Config.Chatter && !Config.ChatReplies || !s_refusals.TryTake(inviter.Id, now))
            return;

        var slots = Slots(character, inviter.Name);
        slots["other"] = mismatch.Name;
        slots["theirs"] = mismatch.Level.ToString();
        var lines = BotChatLines.InviteRefusals(mismatch.Level > character.Level, mismatch.Id == inviter.Id);
        Schedule(now + TimeSpan.FromSeconds(1 + Random.Shared.NextDouble() * 2), ChatType.Whisper, inviter.Name, BotChatLines.PickFresh(lines, slots, Random.Shared, s_memory), true, true);
    }

    /// <summary>
    /// Runs inside the brain's tick: says what is due and now and then thinks of something new to say
    /// </summary>
    public void Update(Character character, DateTime now)
    {
        SayDueLine(now);

        if (now < _nextCheck)
            return;
        _nextCheck = now + s_checkInterval;

        if (bot.Brain.Target != null)
            _foughtAt = now;

        if (!Config.Chatter || character.IsDead)
        {
            if (character.IsDead && !_wasDead && _lastMob != null && now - _foughtAt < s_foeMemory && bot.Brain.Target is not Character)
                Note(character, BotStory.Died, _lastMob);
            _wasDead = character.IsDead;
            return;
        }

        // The mob the bot was on two seconds ago and that is dead now was most likely its kill
        var killed = _lastTarget is { IsDead: true };
        _lastTarget = bot.Brain.Target as Npc ?? (killed ? null : _lastTarget);
        if (_lastTarget is { IsDead: false })
            _lastMob = LocalizationManager.Instance.Get("npcs", "name", _lastTarget.TemplateId);
        else if (!killed)
            _lastTarget = null;

        var anyPlayers = PlayersOnline(now) > 0;
        var random = Random.Shared;

        // What just happened to the bot is noted even when nobody is around, so it is not brought up an hour later
        var leveledUp = _lastLevel >= 0 && character.Level > _lastLevel;
        var questDone = bot.Brain.QuestsCompleted > _lastQuestsDone;
        var revived = _wasDead;
        _lastLevel = character.Level;
        _lastQuestsDone = bot.Brain.QuestsCompleted;
        _wasDead = false;

        if (leveledUp)
            Note(character, BotStory.LevelUp, what: character.Level.ToString());

        if (!anyPlayers)
            return;

        if (IsFocused)
        {
            _party.Update(character, now);
            UpdateChannels(now);
            return;
        }

        var slots = Slots(character, null);
        if (leveledUp)
        {
            if (random.Next(100) < 20)
                Speak(now, ChatType.Ally, BotChatLines.LevelUpWorld, slots, 2, 6);
            SpeakNearPlayer(character, now, BotChatLines.LevelUpLocal, slots, 60);
        }
        else if (questDone)
        {
            SpeakNearPlayer(character, now, BotChatLines.QuestDone, slots, 30);
        }
        else if (revived)
        {
            SpeakNearPlayer(character, now, BotChatLines.Died, slots, 50);
        }
        else if (killed && character.Hpp < 25 && Config.ChatEvents)
        {
            SpeakNearPlayer(character, now, BotChatLines.Events[BotChatEvent.CloseCall], slots, 50);
        }
        else if (killed)
        {
            SpeakNearPlayer(character, now, BotChatLines.KillTaunt, slots, Config.ChatTauntPercent);
        }

        UpdateLegends(character, now);
        UpdateLocal(character, now, slots);
        UpdateNeeds(character, now);
        _party.Update(character, now);
        UpdateChannels(now);
    }

    private void SayDueLine(DateTime now)
    {
        PendingLine due;
        var isFocused = _pending.Count > 0 && IsFocused;
        lock (_lock)
        {
            // Small talk the bot was about to say when it joined the group
            if (isFocused)
                _pending.RemoveAll(line => !line.IsToThePoint);

            var gap = now - _lastSaidAt;
            if (_pending.Count == 0 || gap < s_partGap)
                return;

            // Nothing comes between the two parts of a sentence
            var index = _pending.FindIndex(line => line.IsTyped);
            if (index < 0 && gap >= s_minGap)
                index = _pending.FindIndex(line => line.At <= now);
            if (index < 0 || _pending[index].At > now)
                return;

            due = _pending[index];
            _pending.RemoveAt(index);
        }

        _lastSaidAt = now;
        if (due.IsTyped)
        {
            Send(due.Type, due.Target, due.Text);
            return;
        }

        var text = BotChatLines.ApplyStyle(due.Text, BotChatLines.StyleOf(bot.Name), Random.Shared);
        List<string> messages = due.IsExact || !Config.ChatTypingHabits ? [text] : BotChatTyping.Type(text, bot.Name, Random.Shared);
        Send(due.Type, due.Target, messages[0]);

        var at = now;
        lock (_lock)
        {
            foreach (var rest in messages.Skip(1))
            {
                at += TimeSpan.FromSeconds(1.2 + rest.Length / 14.0);
                _pending.Add(due with { At = at, Text = rest, IsTyped = true });
            }
        }
    }

    /// <summary>
    /// Now and then a bot with a player near it greets that player or mutters something about what it is doing
    /// </summary>
    private void UpdateLocal(Character character, DateTime now, Dictionary<string, string> slots)
    {
        var interval = Math.Max(20, Config.ChatLocalIntervalSeconds);
        if (_nextLocalAt == default)
        {
            _nextLocalAt = now + TimeSpan.FromSeconds(Random.Shared.Next(10, interval));
            return;
        }

        if (now < _nextLocalAt)
            return;
        _nextLocalAt = now + TimeSpan.FromSeconds(interval * (0.3 + Random.Shared.NextDouble() * 1.7));

        var player = NearestPlayer(character);
        if (player == null)
            return;

        if (!_greeted.TryGetValue(player.Id, out var greetedAt) || now - greetedAt > s_greetAgainAfter)
        {
            _greeted[player.Id] = now;
            Speak(now, ChatType.White, GreetingFor(player, BotChatLines.Greet), SlotsFor(character, player), 1, 4);
            return;
        }

        // Someone in the middle of a fight does not chat about the view
        if (bot.Brain.Target != null)
            return;

        var random = Random.Shared;
        if (random.Next(100) < EventMutterPercent && BotWorldNews.MutterAt(character.Transform.ZoneId) is { } mutter)
        {
            Speak(now, ChatType.White, mutter, slots, 0, 3);
            return;
        }

        if (random.Next(100) < LocalTalkPercent)
        {
            var near = OnlineBots().Where(other => CanHear(other.Character, character, ChatType.White)).ToList();
            if (near.Exists(other => other != bot) && Converse(now, ChatType.White, near, BotChatLines.Zone, speaker: bot))
                return;
        }

        var lines = random.Next(100) switch
        {
            < 25 => BotDialogueLines.Surroundings,
            < 50 when Persona is { } persona => BotPersonaLines.All[persona].Mutter,
            _ => random.Next(100) < Config.ChatOffTopicPercent ? BotChatTopicLines.Mutter : BotChatLines.Ambient
        };
        Speak(now, ChatType.White, lines, Slots(character, null, true), 0, 3);
    }

    /// <summary>
    /// Picks what the next conversation is about, the game or something else that was not talked about lately
    /// </summary>
    private static IReadOnlyList<BotChatThread> PickSubject(IReadOnlyList<BotChatThread> aboutTheGame)
    {
        lock (s_lock)
        {
            var subject = BotChatTopicLines.PickSubject(aboutTheGame, Config.ChatOffTopicPercent, DateTime.Now, Random.Shared, s_recentSubjects.Contains);
            if (subject != aboutTheGame)
            {
                s_recentSubjects.Enqueue(subject);
                while (s_recentSubjects.Count > RecentSubjects)
                    s_recentSubjects.Dequeue();
            }

            return BotWorldEventLines.OrTalk(subject, aboutTheGame, Config.ChatEventTalkPercent, Random.Shared);
        }
    }

    private static void CountLine(ChatType type)
    {
        if (type == ChatType.White)
            Interlocked.Increment(ref s_saidLocal);
        else
            Interlocked.Increment(ref s_saidWorld);
    }

    private static bool IsGroupChat(ChatType type) => type is ChatType.Party or ChatType.Raid or ChatType.RaidLeader;

    /// <summary>
    /// Whether a bot would see a line that someone said in a channel
    /// </summary>
    private static bool CanHear(Character listener, Character speaker, ChatType type)
    {
        if (listener == null || speaker == null || listener.IsDead)
            return false;

        return type switch
        {
            ChatType.Ally => listener.Faction?.MotherId == speaker.Faction?.MotherId,
            ChatType.Region => listener.Race == speaker.Race,
            ChatType.Shout or ChatType.Trade or ChatType.GroupFind => GroupOf(listener) != 0 && GroupOf(listener) == GroupOf(speaker),
            ChatType.Party or ChatType.Raid or ChatType.RaidLeader => AreTogether(listener, speaker, type == ChatType.Party),
            ChatType.White => listener.Transform.InstanceId == speaker.Transform.InstanceId
                              && Distance(listener, speaker) <= LocalRadius,
            _ => false
        };
    }

    /// <summary>
    /// Called for every chat line that reaches this bot. A line from a player is looked at once, by the first bot
    /// that receives it, and that bot decides which bots answer, if any.
    /// </summary>
    public void Heard(Character character, ChatType type, uint senderId, string message)
    {
        if (!Config.Chatter)
            return;
        if (type == ChatType.Judge)
        {
            bot.Brain.Justice.HeardInCourt(character, senderId, message);
            return;
        }

        if (type is not (ChatType.White or ChatType.Shout or ChatType.Ally or ChatType.Region or ChatType.Whisper or ChatType.Trade or ChatType.GroupFind)
            && !IsGroupChat(type))
            return;

        var sender = WorldManager.Instance.GetCharacterById(senderId);
        if (sender == null || BotManager.IsBot(sender))
            return;

        var now = DateTime.UtcNow;
        var random = Random.Shared;
        var topic = BotChatLines.Classify(message);

        if (type == ChatType.Whisper)
        {
            // An answer to a call for a group, that comes before small talk
            var facts = Slots(character, sender.Name);
            if ((bot.Brain.Outing.Ask(character, sender, message, now, facts) ?? BotGroups.Ask(bot, character, sender, message, facts)) is { } join)
            {
                Schedule(now + TimeSpan.FromSeconds(random.Next(2, 5)), ChatType.Whisper, sender.Name, BotChatLines.Pick(BotChatLines.JoinAnswers[join], facts, random), isToThePoint: true);
                Interlocked.Increment(ref s_saidReplies);
                return;
            }

            if (Config.ChatAnswerQuestions && BotKnowledge.TryAnswer(sender, message, out var known))
            {
                Schedule(now + TimeSpan.FromSeconds(random.Next(3, 8)), ChatType.Whisper, sender.Name, known, true, true);
                Interlocked.Increment(ref s_saidReplies);
                return;
            }

            // A whisper is meant for this bot alone, so it always gets an answer
            var text = IsFocused
                ? BotChatLines.PickFresh(FocusedReply(character, topic, sender, true), FocusedSlots(character, sender.Name), random, s_memory)
                : BotChatLines.PickFresh(ReplyLines(topic, sender) ?? BotChatLines.WhisperFallback, SlotsFor(character, sender), random, s_memory);
            Met(character, sender, BotBond.Talked);
            Schedule(now + TimeSpan.FromSeconds(random.Next(2, 6)), ChatType.Whisper, sender.Name, text, isToThePoint: true);
            if (text != null)
                Interlocked.Increment(ref s_saidReplies);
            return;
        }

        lock (s_lock)
        {
            foreach (var old in s_heard.Where(entry => now - entry.Value > s_sameLineWindow).Select(entry => entry.Key).ToList())
                s_heard.Remove(old);

            // Every bot in the channel receives the same line, only the first one deals with it
            if (!s_heard.TryAdd((senderId, message), now))
                return;
        }

        // Whoever calls for others is not answering the last bot that did
        var call = type == ChatType.White || IsGroupChat(type) ? null : BotGroupCallRules.Read(message, type == ChatType.GroupFind, s_callZones.Value);
        if (call is { IsOwn: true } && Volunteer(sender, call, now))
            return;

        // A short answer to a call for a group and an offer for real wares come before small talk
        if (!IsGroupChat(type) && call is not { IsOwn: true } && (AnswerCall(sender, type, message, now) || AnswerOffer(sender, type, message, now)))
            return;

        if (call is { IsOwn: false } && Volunteer(sender, call, now))
            return;

        // Other talk about a group gets a bot that walks over and says so in the channel
        if (topic == BotChatTopic.Group && call == null && !IsGroupChat(type) && Config.GroupFinder
            && (TeamManager.Instance.GetActiveTeamByUnit(sender.Id) is not { IsParty: true } party || party.MembersCount() < BotGroups.PartySize))
        {
            var faction = sender.Faction?.MotherId ?? 0;
            var joiner = OnlineBots()
                .Where(other => other.Character is { } candidate
                                && candidate.Transform.InstanceId == sender.Transform.InstanceId
                                && other.Social.CanAnswerGroupCall(candidate, sender)
                                && BotPartyRules.FitsGroup(sender.Level, candidate.Level, Config.GroupFinderLevelGap,
                                    candidate.GetDistanceTo(sender), Config.GroupFinderRadius, (candidate.Faction?.MotherId ?? 0) == faction))
                .OrderBy(other => other.Character.GetDistanceTo(sender))
                .FirstOrDefault();
            if (joiner?.Character is { } coming)
            {
                joiner.Social.AnswerGroupCall(sender, now);
                joiner.Social.Chatter.TellOnMyWay(coming, sender, type, now);
                return;
            }
        }

        // A question the game data has an answer to is always answered, that is what a helpful player would do
        if (Config.ChatAnswerQuestions && BotKnowledge.TryAnswer(sender, message, out var answer))
        {
            var helpers = Listeners(sender, type);
            if (helpers.Count > 0)
            {
                // In a channel many people talk at once, so the answer says who it is for
                if (type != ChatType.White && !IsGroupChat(type))
                    answer = $"{sender.Name}: {answer}";
                helpers[random.Next(helpers.Count)].Social.Chatter.Schedule(now + TimeSpan.FromSeconds(random.Next(3, 8)), AnswerChannel(type), null, answer, true, true);
                Interlocked.Increment(ref s_saidReplies);
            }

            return;
        }

        lock (s_lock)
        {
            if (now < s_nextReplyAt || (topic == BotChatTopic.None && !IsSentence(message)))
                return;

            // Bots next to the player and in the same group answer more readily than a whole channel does
            var chance = type == ChatType.White || IsGroupChat(type) ? Config.ChatReplyChancePercent * 2 : Config.ChatReplyChancePercent;
            var isLegend = LegendOf(sender, null) != null;
            if (topic == BotChatTopic.None)
                chance /= isLegend ? 2 : 3;
            if (isLegend)
                chance = chance * 3 / 2;
            if (random.Next(100) >= chance)
                return;

            s_nextReplyAt = now + s_replyGap;
        }

        var listeners = Listeners(sender, type);
        var count = topic == BotChatTopic.Greeting && random.Next(3) == 0 ? 2 : 1;
        var delay = 0;

        // Those who know the player come first
        var friends = PickSome(listeners.Where(other => BondOf(other, sender) != null).ToList(), type, count);
        foreach (var other in friends.Concat(PickSome(listeners.Except(friends).ToList(), type, count - friends.Count)))
        {
            var chatter = other.Social.Chatter;
            var text = chatter.IsFocused
                ? FocusedReply(other.Character, topic, sender, false) is { } focused ? BotChatLines.PickFresh(focused, chatter.FocusedSlots(other.Character, sender.Name), random, s_memory) : null
                : BotChatLines.PickFresh(chatter.ReplyLines(topic, sender) ?? BotPersonaLines.Reactions(chatter.Persona, BotReaction.Follow, random),
                    chatter.SlotsFor(other.Character, sender), random, s_memory);
            if (text == null)
                continue;

            delay += random.Next(2, 6);
            chatter.Schedule(now + TimeSpan.FromSeconds(delay), AnswerChannel(type), null, text, isToThePoint: true);
            chatter.Met(other.Character, sender, BotBond.Talked);
            Interlocked.Increment(ref s_saidReplies);
        }
    }

    /// <summary>Only the leader of a raid can write in its own channel</summary>
    private static ChatType AnswerChannel(ChatType type) => type == ChatType.RaidLeader ? ChatType.Raid : type;

    /// <summary>
    /// Whether a line that is about nothing in particular is long enough to react to
    /// </summary>
    internal static bool IsSentence(string message) => message is { Length: >= 10 } && message.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 3;

    /// <summary>
    /// What the bot picks its answer from
    /// </summary>
    /// <returns>Null when there is nothing to say about the topic</returns>
    private IReadOnlyList<string> ReplyLines(BotChatTopic topic, Character sender)
    {
        if (LegendAnswer(topic, sender) is { } awe)
            return awe;
        if (!BotChatLines.Replies.TryGetValue(topic, out var usual))
            return null;
        if (topic == BotChatTopic.Greeting)
            return GreetingFor(sender, usual);
        return topic == BotChatTopic.Question && Persona is { } persona && Random.Shared.Next(100) < 45 ? BotPersonaLines.All[persona].Question : usual;
    }

    private void SpeakNearPlayer(Character character, DateTime now, IReadOnlyList<string> lines, Dictionary<string, string> slots, int chancePercent)
    {
        if (Random.Shared.Next(100) >= chancePercent || NearestPlayer(character) == null)
            return;

        Speak(now, ChatType.White, lines, slots, 1, 4);
    }

    private void Speak(DateTime now, ChatType type, IReadOnlyList<string> lines, Dictionary<string, string> slots, int minDelay, int maxDelay, bool isToThePoint = false)
    {
        var text = BotChatLines.PickFresh(lines, slots, Random.Shared, s_memory);
        if (text == null)
            return;

        Schedule(now + TimeSpan.FromSeconds(Random.Shared.Next(minDelay, maxDelay + 1)), type, null, text, isToThePoint: isToThePoint);
        CountLine(type);
    }

    private void Send(ChatType type, string target, string text)
    {
        // Field order of CSSendChatMessagePacket
        bot.Send<CSSendChatMessagePacket>(stream =>
        {
            stream.Write((short)type);
            stream.Write((short)0);
            stream.Write(0);
            stream.Write(target ?? "");
            stream.Write(text);
            stream.Write((byte)0); // language
            stream.Write(0); // ability
        });
    }

    /// <summary>
    /// The values a line can mention. Anything the game data has no name for is left out, lines that need it are then skipped.
    /// </summary>
    /// <param name="withSurroundings">Whether to look around for someone who stands there</param>
    private Dictionary<string, string> Slots(Character character, string addressee, bool withSurroundings = false)
    {
        var slots = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["level"] = character.Level.ToString(),
            ["day"] = BotChatLines.DayName(DateTime.Now)
        };

        try
        {
            if (withSurroundings)
            {
                slots["hour"] = HourName(TimeManager.Instance.GetTime);
                slots["npc"] = NameNearby(character);
            }

            var zoneId = character.Transform.ZoneId;
            var zone = ZoneManager.Instance.GetZoneByKey(zoneId) ?? ZoneManager.Instance.GetZoneById(zoneId);
            if (zone != null)
                slots["zone"] = ZoneName(zone.GroupId);

            var questId = bot.Brain.CurrentQuestId;
            if (questId != 0)
                slots["quest"] = LocalizationManager.Instance.Get("quest_contexts", "name", questId);
        }
        catch (Exception e)
        {
            Logger.Debug(e, "Could not look up names for a chat line");
        }

        try
        {
            var tree = BotBuildRules.ClassOf(BotBuilds.TreesOf(character))?.Name ?? BotChatLines.TreeName(character.Ability1);
            if (tree != null)
                slots["class"] = tree;

            // Something from its own bags to offer or ask for
            var questItems = BotOutfitter.QuestItems(character);
            var wares = character.Inventory.Bag.Items
                .Where(item => BotTrader.CanSell(item.Template, item.HasFlag(Items.ItemFlag.SoulBound), questItems.Contains(item.TemplateId)))
                .ToList();
            if (wares.Count > 0)
            {
                var ware = wares[Random.Shared.Next(wares.Count)].Template;
                var wareName = LocalizationManager.Instance.Get("items", "name", ware.Id, ware.Name);
                if (!string.IsNullOrWhiteSpace(wareName))
                {
                    slots["item"] = wareName;
                    var worth = BotTrader.FairValue(ware.Refund, ware.Price);
                    slots["price"] = BotChatLines.FormatPrice(worth);

                    // What somebody else would rather pay, when that is another price at all
                    if (BotChatLines.FormatPrice(worth * 4 / 5) is var less && less != slots["price"])
                        slots["less"] = less;
                }
            }
        }
        catch (Exception e)
        {
            Logger.Debug(e, "Could not look up the class or wares for a chat line");
        }

        if (!string.IsNullOrWhiteSpace(_lastMob))
            slots["mob"] = _lastMob;
        if (!string.IsNullOrWhiteSpace(addressee))
            slots["name"] = addressee;
        return slots;
    }

    /// <summary>
    /// The name of a zone as the map shows it. The game data keeps it in another column than all other names.
    /// </summary>
    internal static string ZoneName(uint zoneGroupId) => LocalizationManager.Instance.Get("zone_groups", "display_text", zoneGroupId);

    private static Character NearestPlayer(Character character)
    {
        Character nearest = null;
        var nearestDistance = float.MaxValue;
        foreach (var other in WorldManager.GetAround<Character>(character, LocalRadius))
        {
            if (other == character || other.IsDead || other.Invisible || BotManager.IsBot(other))
                continue;

            var distance = Distance(character, other);
            if (distance < nearestDistance)
            {
                nearest = other;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private static float Distance(Character a, Character b)
    {
        var from = a.Transform.World.Position;
        var to = b.Transform.World.Position;
        return MathF.Sqrt(MathF.Pow(to.X - from.X, 2) + MathF.Pow(to.Y - from.Y, 2));
    }

    /// <summary>The bots that are free for small talk</summary>
    private static List<Bot> OnlineBots() => AllOnlineBots().Where(other => !other.Social.Chatter.IsFocused).ToList();

    private static List<Bot> AllOnlineBots()
    {
        return BotManager.Instance.GetBots().Where(other => other.IsOnline && !other.IsLeaving).ToList();
    }

    private static int PlayersOnline(DateTime now)
    {
        List<Character> players;
        lock (s_lock)
        {
            if (now - s_playersCountedAt < s_playerCountInterval)
                return s_playersOnline;

            s_playersCountedAt = now;
            players = WorldManager.Instance.GetAllCharacters().Where(player => !BotManager.IsBot(player)).ToList();
            s_playersOnline = players.Count;
            s_onlinePlayers = players;
        }

        FindLegends(players);
        WatchPlayers(players, now);
        return players.Count;
    }
}
