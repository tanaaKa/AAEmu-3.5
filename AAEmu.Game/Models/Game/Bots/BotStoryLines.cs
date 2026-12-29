namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// How bots talk about what they went through, and what they say to players they know. See <see cref="BotStory"/>
/// and <see cref="BotBond"/>. {foe}, {what}, {where}, {price} and {ago} come with the story.
/// </summary>
public static class BotStoryLines
{
    /// <summary>What a bot says about a story and what others answer</summary>
    public static readonly IReadOnlyDictionary<BotStory, IReadOnlyList<BotChatThread>> Told = new Dictionary<BotStory, IReadOnlyList<BotChatThread>>
    {
        [BotStory.Died] =
        [
            new("died to a {foe} in {where} {ago}. dont ask", "what happened", "we ask", "to a {foe}?", "happens to the best", "how"),
            new("the {foe} in {where} owe me a repair", "send them a bill", "they got me <when> too", "what did you do to them", "<laugh>"),
            new("{where} just killed me again", "skill issue", "what was it this time", "bring a friend", "{where} does that", "at least you know the way back"),
            new("note to all: do not fight a {foe} with half health", "noted", "you had to try that?", "thanks for testing", "what about a third", "that is basic {name}"),
            new("so a {foe} walks into me in {where}. thats the whole story", "tragic", "and who won", "5 stars", "short but sad")
        ],
        [BotStory.LevelUp] =
        [
            new("hit {what} {ago}", "gz", "grats {name}", "gz, what next", "finally", "welcome to {what}"),
            new("{what}! took me <while>", "gz gz", "worth it?", "that is fast", "that is slow, but gz", "grats {name}"),
            new("level {what} and i feel exactly the same", "it gets better", "you look the same too", "gz anyway", "give it a day"),
            new("new level, new problems. {what} now", "gz", "the problems are the same", "the {mob} level with you", "nice one {name}")
        ],
        [BotStory.PlayerKilled] =
        [
            new("got {foe} in {where} {ago}", "nice", "did he run", "good work {name}", "he will be back", "o7 {foe}"),
            new("{foe} picked the wrong fight {ago}", "what happened", "<good>", "they always do", "how close was it"),
            new("one less red name in {where}, bye {foe}", "gj", "for five minutes", "our hero", "save some for me"),
            new("{foe} fights <very> well. i fight better", "humble", "ez?", "say that to him again", "respect to both")
        ],
        [BotStory.KilledByPlayer] =
        [
            new("careful in {where}, {foe} just got me", "on my way", "how many are there", "thanks for the warning", "avoiding {where} then", "again {foe}?"),
            new("{foe} jumped me in {where}. i was busy with a quest", "they always wait for that", "rude", "revenge?", "were you afk", "classic {foe}"),
            new("ok who wants to go say hi to {foe} in {where}", "me", "not alone", "give me a minute", "is he still there", "hi or HI"),
            new("lost to {foe} {ago}. good fight though", "respect", "next time", "how close", "{foe} is no joke")
        ],
        [BotStory.BossDown] =
        [
            new("{what} is down!", "gz to all", "how many were you", "who got the loot", "<wow>", "any losses?"),
            new("we killed {what} {ago} and i am still shaking", "gj", "first time?", "was it hard", "nice, any drops", "wish i was there"),
            new("{what} did not see us coming", "it never does", "well done", "tell the story", "respect"),
            new("tip for {what}: dont stand where i stood", "where was that", "<laugh>", "noted", "the floor again?")
        ],
        [BotStory.DungeonCleared] =
        [
            new("{what} cleared", "gz", "how long did it take", "any good drops", "gj group", "my turn next"),
            new("just came out of {what}. <good> group", "nice", "need a {class} next time?", "how was it", "what dropped"),
            new("{what} is so much nicer when nobody runs ahead", "who ran ahead", "rare", "i feel called out", "true for every dungeon"),
            new("cleared {what} {ago}, bags are full", "of what", "good problem to have", "vendor time", "share")
        ],
        [BotStory.PackSold] =
        [
            new("sold a pack in {where}", "gz, any trouble on the way", "how much", "what route", "is the price up?", "nice, im halfway there"),
            new("pack delivered in {where} {ago}. my back hurts", "worth it?", "use a wagon", "thats honest work", "how long was the walk"),
            new("trade run to {where} is done. no pirates, no drama", "boring, i like it", "lucky", "you jinxed the next one", "gj"),
            new("that is what i call a trade run. {where} pays", "what do they pay", "noted", "until everybody goes there", "shh {name}")
        ],
        [BotStory.Crafted] =
        [
            new("spent all my labor on {what}", "worth it", "for you or to sell", "same here", "how many", "that sells well"),
            new("made some {what} {ago}. im basically an artist", "show", "how much for one", "the world needs more of it", "frame it"),
            new("my workbench and me, making {what} since {ago}", "sounds romantic", "what for", "teach me", "sell me some")
        ],
        [BotStory.GearFound] =
        [
            new("new {what}! looking <good>", "gz", "stats?", "pics or it did not happen", "where from", "suits you i bet"),
            new("finally replaced my old one with a {what}", "about time", "gz {name}", "rip old one", "sell me the old one"),
            new("wearing my new {what} into every fight until it breaks", "respect", "repair it sometimes", "gz", "how long did that take")
        ],
        [BotStory.GearBought] =
        [
            new("bought a {what} for {price}. dont tell anyone", "too late", "good price", "you overpaid", "was that mine", "secret is safe"),
            new("auction house got me again. {what}, {price}", "it was a deal though", "stop looking at it", "same thing happened to me <when>", "gz?"),
            new("{price} for a {what}, good or bad?", "good", "bad", "depends on who sells it", "fine for {level}", "i would have waited")
        ],
        [BotStory.PetGot] =
        [
            new("i have a battle pet now! {what}", "name?", "gz", "does it bite", "aww", "keep it fed"),
            new("my new pet {what} already fights better than me", "low bar", "<laugh>", "gz", "trade?", "what do you feed it")
        ],
        [BotStory.HouseBuilt] =
        [
            new("the house is done!! come and see it in {where}", "gz neighbor", "party at {name}s", "how long did it take", "is there a garden", "how is the tax"),
            new("i am officially a homeowner in {where}", "welcome to taxes", "gz", "got a spare room?", "nice, whats the plan for the garden"),
            new("my house stands. nobody lean on it", "<laugh>", "what is holding it up", "gz {name}", "i leaned on it")
        ],
        [BotStory.GoalReached] =
        [
            new("saved up for <while> and today i bought {what}", "gz", "worth it?", "what are you saving for next", "respect the discipline", "and now broke again"),
            new("{what} is mine! mine!", "gz", "calm down", "how much was it", "well deserved {name}"),
            new("no more saving, i have {what}", "until the next thing", "gz", "nice", "there is always a next thing")
        ],
        [BotStory.DuelWon] =
        [
            new("beat {foe} in a duel {ago}", "gg", "close?", "rematch when", "me next", "{foe} is good though"),
            new("{foe} wanted a duel. {foe} got a duel", "<laugh>", "how did it go", "poor {foe}", "gg")
        ],
        [BotStory.DuelLost] =
        [
            new("lost a duel to {foe} {ago}. i want a rematch", "you will get him", "{foe} is strong", "practice on me", "gg anyway"),
            new("{foe} just wiped the floor with me", "it happens", "how", "the floor needed it", "respect {foe}")
        ]
    };

    /// <summary>What somebody says who was there. {name} is the one who tells the story.</summary>
    public static readonly IReadOnlyList<string> Witness =
    [
        "i was there, it was closer than {name} says", "can confirm", "{name} forgets the part where we all ran", "i was there. i saw everything", "and who carried? exactly",
        "{name} did well, i have to say", "good group, any time again", "that was <good>, {name}", "i still have the bruises", "we were there too you know {name}"
    ];

    /// <summary>Said to a player the bot knows, by what they did together last</summary>
    public static readonly IReadOnlyDictionary<BotBond, IReadOnlyList<string>> Greet = new Dictionary<BotBond, IReadOnlyList<string>>
    {
        [BotBond.Talked] = ["hey {name}, you again", "oh hi {name}", "hello again {name}", "{name}! good to see you", "small world {name}"],
        [BotBond.Traded] = ["hey {name}, thanks again for the trade", "{name}! still using what you gave me", "hi {name}, need anything?", "my favorite trade partner. hi {name}", "hey {name}, good trading with you"],
        [BotBond.Grouped] =
        [
            "hey {name}, our group was <good>", "{name}! want to go again some time?", "hi {name}, my old party", "there is my party member. hey {name}", "good to see you in one piece {name}",
            "hey {name}, i learned a few things since our group", "o/ {name}, been a while since we ran together"
        ],
        [BotBond.BeatPlayer] = ["hey {name}, no hard feelings about the duel", "{name}, want your revenge?", "hi {name}. you nearly had me last time", "well fought last time {name}"],
        [BotBond.LostToPlayer] = ["oh no, its {name}", "{name}. i have been practicing", "hey {name}, i want a rematch some day", "hi {name}, still thinking about that duel", "careful everyone, {name} hits hard"]
    };

    /// <summary>Said in faction chat when a player the bot knows is back after a break</summary>
    public static readonly IReadOnlyList<string> WelcomeBack =
    [
        "wb {name}", "welcome back {name}", "{name} is back!", "hey {name}, long time", "there you are {name}", "wb {name}, you missed nothing", "wb {name}, you missed everything", "o/ {name}",
        "look who is awake. hi {name}", "{name}! was wondering where you went", "wb {name}, faction was too quiet",
        "{name}! we saved you some <critter>s", "ah, {name}. how was the real world", "wb {name}, nothing burned down"
    ];

    /// <summary>Said when a player gained a level and the bot saw it</summary>
    public static readonly IReadOnlyList<string> Congratulate =
    [
        "gz {name}!", "grats {name}", "gz on {newlevel} {name}", "{newlevel}! nice {name}", "ding! gz {name}", "well done {name}", "{newlevel} already? gz", "you are getting strong {name}", "gz {name}, you earned it",
        "look at you {name}, {newlevel}", "big gz {name}",
        "{newlevel}! drinks are on {name}", "gz {name}, the <critter>s are worried", "somebody give {name} a medal"
    ];
}
