using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Something about what a group with a player is doing that a bot can bring up between two fights
/// </summary>
public enum BotPartySubject
{
    /// <summary>{name} is hurt or out of mana</summary>
    Supplies,

    /// <summary>The boss {foe} is near</summary>
    Boss,

    /// <summary>{left} more {prey} are missing for {quest}, a quest of the player</summary>
    Hunt,

    /// <summary>{left} more {prize} are missing for {quest}, monsters around here drop it</summary>
    Collect,

    /// <summary>{quest} can be handed in</summary>
    HandIn,

    /// <summary>{count} monsters stand close together, most of them {foe}</summary>
    Camp,

    /// <summary>The group fought {mob} a moment ago</summary>
    Next,

    NoHealer,
    NoTank
}

/// <summary>
/// What bots say in a group with a player, which is nothing but what the group does and how. A line can name {tank}, {healer}
/// and {lead}, the player the bots go with, and what belongs to its subject, see <see cref="BotPartySubject"/>.
/// </summary>
public static class BotPartyFocusLines
{
    public static readonly IReadOnlyDictionary<BotPartySubject, IReadOnlyList<BotChatThread>> Talk = new Dictionary<BotPartySubject, IReadOnlyList<BotChatThread>>
    {
        [BotPartySubject.Supplies] =
        [
            new("wait for {name} before the next pull", "ok, waiting", "sure", "no rush"),
            new("{name} needs a moment, dont pull yet", "holding", "ok", "tell us when you are ready {name}"),
            new("{name} is running low, short break", "good idea", "ok, eat something {name}", "standing by"),
            new("let {name} recover first", "yep", "ok, next pull after that", "waiting"),
            new("hold on, {name} is not full yet", "holding", "got it", "take your time {name}")
        ],
        [BotPartySubject.Boss] =
        [
            new("{foe} is close. everybody full?", "ready", "ready when you are {lead}", "say when"),
            new("{foe} next. {tank} goes in first, the rest waits a second", "got it", "waiting for {tank}", "ok, no early shots"),
            new("on {foe}, step out when it starts a long cast", "will do", "or stun it if you have one ready", "ok, watching the cast bar"),
            new("keep {healer} away from {foe}", "yep, healer stays behind us", "ok", "{healer}, stand at the back"),
            new("clear the small ones around {foe} first?", "yes, less trouble later", "your call {lead}", "id do that"),
            new("save your big cooldowns for {foe}", "saving them", "ok", "good point"),
            new("all on {foe} once it is on {tank}", "ok", "got it", "on it"),
            new("{lead}, do we take {foe}?", "we can do that", "im in", "only with full mana")
        ],
        [BotPartySubject.Hunt] =
        [
            new("{left} more {prey} for {quest}", "on it", "there are some right here", "ok, lets finish that"),
            new("we still need {left} {prey}", "got it", "ok", "plenty of them around"),
            new("{lead}, {left} {prey} left for {quest}", "lets go", "almost there", "ok, same target everyone"),
            new("lets stay here, {quest} needs {left} more {prey}", "ok", "works for me", "yep"),
            new("{prey} first, {left} to go", "ok", "on {prey}", "got it")
        ],
        [BotPartySubject.Collect] =
        [
            new("{left} more {prize} for {quest}", "ok, the ones around here drop it", "keep killing then", "got it"),
            new("{lead} still needs {left} {prize}", "lets keep going", "ok", "check the corpses {lead}"),
            new("we need {left} more {prize}, stay around here", "ok", "yep", "they drop from these"),
            new("dont forget to loot, {quest} needs {left} {prize}", "good point", "ok", "right")
        ],
        [BotPartySubject.HandIn] =
        [
            new("{quest} is done, you can hand it in {lead}", "nice", "then lets go back", "or do we clear the rest first?"),
            new("{lead}, {quest} is finished. go back now?", "ready to move", "your call", "following"),
            new("thats all for {quest}", "good, whats next {lead}?", "ok, lead the way", "nice")
        ],
        [BotPartySubject.Camp] =
        [
            new("{count} of them close together, lets pull one at a time", "ok", "yes please", "small pulls, got it"),
            new("careful, {count} mobs right here", "seen them", "stay close then", "ok"),
            new("same target please, {count} at once is a lot", "on {lead}s target", "ok", "got it"),
            new("{tank}, can you pull one {foe} out of there?", "good idea, away from the others", "wait for {tank} everyone", "ok"),
            new("watch your back here, lots of {foe}", "ok", "watching", "nobody run ahead")
        ],
        [BotPartySubject.Next] =
        [
            new("more {mob} or do we move on?", "your call {lead}", "either way", "i can keep going"),
            new("ready for the next {mob}", "same", "ready", "ready here too"),
            new("next one? im good to go", "ready", "go ahead {lead}", "ready"),
            new("{lead}, pick the next target", "on you {lead}", "ready", "waiting for your pull"),
            new("those {mob} go down faster if we all hit the same one", "true", "ok, on {lead}s target", "agreed")
        ],
        [BotPartySubject.NoHealer] =
        [
            new("no healer with us, keep your potions ready", "ok", "got some left", "small pulls then"),
            new("we have no healer, so one pull at a time", "ok", "agreed", "yep"),
            new("no healer, so step out of everything", "will do", "ok", "watching the cast bars")
        ],
        [BotPartySubject.NoTank] =
        [
            new("nobody tanks here, so dont pull too many", "ok", "one at a time then", "agreed"),
            new("no tank with us, slow whatever runs at {healer}", "ok", "got it", "watching {healer}"),
            new("without a tank we better kill things fast. same target", "ok", "on {lead}s target", "yep")
        ]
    };

    /// <summary>What a bot says when it joins, {role} is what it does in the group</summary>
    public static readonly IReadOnlyList<string> Joined =
    [
        "{role} here, ready", "ready, what are we killing?", "{role} here. where to {name}?", "ready, lead the way", "here. i am the {role}", "{role}, ready when you are", "ready. whats the plan {name}?"
    ];

    /// <summary>What a bot answers a player of its own group. A topic that is not in here gets no answer.</summary>
    public static readonly IReadOnlyDictionary<BotChatTopic, IReadOnlyList<string>> Replies = new Dictionary<BotChatTopic, IReadOnlyList<string>>
    {
        [BotChatTopic.Greeting] = ["hey, ready", "hi {name}, whats the plan?", "hey {name}, {role} here", "hi, ready when you are", "ready to go", "hey, where to?"],
        [BotChatTopic.Farewell] = ["ok, good run", "ok {name}, ty for the group", "alright, was a good group"],
        [BotChatTopic.Thanks] = ["np", "sure, next one?", "np, ready for more", "np {name}"],
        [BotChatTopic.Cheer] = ["gj", "nice, next?", "good work, ready for the next one", "gj all"],
        [BotChatTopic.Question] =
        [
            "your call {name}", "you decide {name}, im on your target", "dont know, but im ready to pull", "not sure. do we go on?", "up to you {name}", "no idea, lets see how the next pull goes"
        ],
        [BotChatTopic.Group] = ["we can start any time {name}", "ready with who we have", "im the {role}, ready"],
        [BotChatTopic.BotAccusation] = ["less talk, more pulls", "im the {role}, thats all you need to know", "lets focus on the fight", "whos the next target?"]
    };

    /// <summary>For a whisper of the own group that is about nothing a bot has an answer to</summary>
    public static readonly IReadOnlyList<string> Unsure = ["ok {name}", "say the word and i do it", "ready when you are", "ok, im on your target", "whisper help if you want to know what i can do"];

    /// <summary>For a whisper of somebody else</summary>
    public static readonly IReadOnlyList<string> Busy = ["in a group right now, later", "busy, we are in the middle of something", "cant talk, group", "in a party atm, try me later", "later {name}, we are fighting"];
}

/// <summary>What a bot sees of its group and the place it is in</summary>
/// <param name="Foe">Name of the boss near by, null without one</param>
/// <param name="Crowd">How many monsters stand near by</param>
/// <param name="CrowdName">What most of them are called</param>
/// <param name="Weary">Who is hurt or out of mana, null when nobody is</param>
/// <param name="Mob">What the group fought a moment ago, null when it did not fight</param>
public sealed record BotPartySituation(string Foe, int Crowd, string CrowdName, string Weary, string Mob, bool HasHealer, bool HasTank, int Size)
{
    /// <summary>A quest of the player that is about what is around here</summary>
    public BotPartyQuest Quest { get; init; }
}

/// <summary>A quest of the player a group is with</summary>
/// <param name="Prey">Who has to be killed, null when it is not one kind of monster</param>
/// <param name="Prize">What has to be collected, null when nothing has to</param>
/// <param name="Left">How many are missing, 0 when the quest can be handed in</param>
public sealed record BotPartyQuest(string Name, string Prey, string Prize, int Left);

/// <summary>
/// The decisions about what to say in a group that need no game state, so they can be tested on their own
/// </summary>
public static class BotPartyFocusRules
{
    /// <summary>This many monsters near by are worth a warning</summary>
    private const int CrowdSize = 4;

    /// <summary>Below this many percent somebody needs a break</summary>
    public const int WearyPercent = 35;

    private static readonly HashSet<BotChatEvent> s_events =
    [
        BotChatEvent.DuelAccepted, BotChatEvent.DuelDeclined, BotChatEvent.DuelWon, BotChatEvent.DuelLost, BotChatEvent.DuelDraw,
        BotChatEvent.TradeAccepted, BotChatEvent.TradeDeclined, BotChatEvent.TradeDone, BotChatEvent.PartyJoined, BotChatEvent.PartyLeft,
        BotChatEvent.OutingDone, BotChatEvent.OutingFailed, BotChatEvent.BossDown, BotChatEvent.BossAbsent, BotChatEvent.RiftDone,
        BotChatEvent.WarWon, BotChatEvent.WarLost, BotChatEvent.WarNoShow
    ];

    /// <summary>
    /// Whether a bot in a group with a player still says something about an event. An answer to a duel or a trade is no small talk.
    /// </summary>
    public static bool MaySpeakOf(BotChatEvent what) => s_events.Contains(what);

    public static bool IsBoss(NpcGradeType grade) => grade is NpcGradeType.BossA or NpcGradeType.BossB or NpcGradeType.BossC or NpcGradeType.BossS;

    /// <summary>
    /// What there is to talk about, the most urgent first. Nothing when the group just stands around.
    /// </summary>
    public static List<BotPartySubject> Subjects(BotPartySituation situation)
    {
        var subjects = new List<BotPartySubject>();
        var isAtWork = situation.Mob != null || situation.Foe != null || situation.Crowd > 0;
        if (situation.Weary != null && isAtWork)
            subjects.Add(BotPartySubject.Supplies);
        if (situation.Foe != null)
            subjects.Add(BotPartySubject.Boss);
        if (situation.Quest is { Left: 0 })
            subjects.Add(BotPartySubject.HandIn);
        else if (situation.Quest is { Prize: not null })
            subjects.Add(BotPartySubject.Collect);
        else if (situation.Quest is { Prey: not null })
            subjects.Add(BotPartySubject.Hunt);
        if (situation.Crowd >= CrowdSize)
            subjects.Add(BotPartySubject.Camp);
        if (situation.Mob != null)
            subjects.Add(BotPartySubject.Next);
        if (isAtWork && situation.Size >= 3 && !situation.HasHealer)
            subjects.Add(BotPartySubject.NoHealer);
        if (isAtWork && situation.Size >= 3 && !situation.HasTank)
            subjects.Add(BotPartySubject.NoTank);
        return subjects;
    }

    /// <summary>
    /// Picks what to talk about. Somebody who needs a break comes before everything else, the rest takes turns.
    /// </summary>
    /// <param name="last">What the group talked about last, it is left out when there is something else</param>
    public static BotPartySubject? Pick(IReadOnlyList<BotPartySubject> subjects, BotPartySubject? last, Random random)
    {
        if (subjects.Count == 0)
            return null;
        if (subjects[0] == BotPartySubject.Supplies && last != BotPartySubject.Supplies)
            return BotPartySubject.Supplies;

        var others = subjects.Where(subject => subject != last).ToList();
        return others.Count == 0 ? subjects[0] : others[random.Next(others.Count)];
    }
}
