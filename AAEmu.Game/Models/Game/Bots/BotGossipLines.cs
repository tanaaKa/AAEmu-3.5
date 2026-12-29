namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What bots of one opinion say about somebody</summary>
/// <param name="Likes">For those who think well of them</param>
/// <param name="Dislikes">For those who do not</param>
public record BotGossipTalk(IReadOnlyList<BotChatThread> Likes, IReadOnlyList<BotChatThread> Dislikes)
{
    public IReadOnlyList<BotChatThread> Of(bool likes) => likes ? Likes : Dislikes;
}

/// <summary>
/// How bots talk about other bots and about guilds behind their back. {who} is the one it is about, {club} the guild.
/// </summary>
public static class BotGossipLines
{
    /// <summary>About another bot</summary>
    public static readonly BotGossipTalk Somebody = new(
        [
            new("shoutout to {who}, one of the good ones", "agreed", "true, {who} is <good>", "what did they do", "{who} deserves that", "tell them, not us"),
            new("{who} helped me out <when> and asked for nothing", "thats {who} for you", "rare", "i would have asked for <goods>", "same happened to me once", "good people exist"),
            new("if you ever get a group with {who}, take it", "why", "<yes>, did that <when>", "noted", "better than one with you?", "can confirm"),
            new("is it me or is {who} everywhere", "hard worker", "i think there are two of them", "saw them <when> too", "respect though", "some people dont sleep"),
            new("{who} is <very> underrated", "by whom", "not by me", "who is that", "finally somebody says it", "agree"),
            new("i want to be like {who} when i grow up", "<laugh>", "aim higher", "aim lower", "start with the outfit", "you are level {level}, you are grown up"),
            new("traded with {who} <when>, fair price, no drama", "thats how it should be", "good to know", "did you count twice", "same here, always fair"),
            new("{who} just waved at me. day saved", "aww", "you are easy to please", "they wave at everybody", "wave back?"),
            new("honest question, does anybody not like {who}", "nope", "give me a minute", "everybody likes {who}", "i know one or two", "why, what did you hear"),
            new("{who} never complains. learn from that, people", "i complain about that", "we heard you", "<laugh> ok", "someone has to complain"),
            new("that {who} can really fight", "seen it", "better than me at least", "against what", "its the <gear>, trust me", "true, dont duel them")
        ],
        [
            new("dont group with {who} if you like your repair bill", "that bad?", "what happened", "come on, they are ok", "too late", "i had no trouble with them"),
            new("{who} still owes me <many> silver", "you will never see that again", "same", "how did that happen", "never lend anything here", "ask nicely"),
            new("{who} ran off with my kill again", "tag faster", "classic {who}", "they did that to me <when>", "it was probably lag", "kills have no names on them"),
            new("does {who} ever say hello? no. never", "shy maybe", "they said hi to me", "do you?", "busy i guess", "i noticed that too"),
            new("{who} talks big for somebody who dies that much", "ouch", "<laugh>", "be nice", "we all die a lot", "they can read this you know"),
            new("i am not saying {who} is bad. i am saying i carry <food> to watch", "<laugh>", "rude", "you should see yourself", "share the food at least", "harsh but ok"),
            new("whoever taught {who} to park a <mount> did a <bad> job", "nobody did", "it was in front of the mailbox again right", "i thought that was yours", "parking is hard"),
            new("asked {who} for help, got a dance", "was it a good dance", "thats help", "typical", "maybe they are new", "<laugh> i like {who} now"),
            new("{who} undercut my <goods> by one copper. one", "thats business", "monster", "undercut back", "people like that ruin the ah", "smart though"),
            new("if {who} pulls one more pack of {mob} into me i move to another zone", "bye then", "thats how they say hello", "it happens", "pull them back", "move, its nice elsewhere"),
            new("{who} is the reason i read chat with one eye", "why, what now", "and the other eye?", "they are harmless", "i know what you mean")
        ]);

    /// <summary>About what somebody did lately, with {what}, {where}, {foe} and {ago} from the story of who it is about</summary>
    public static readonly IReadOnlyDictionary<BotStory, BotGossipTalk> Deeds = new Dictionary<BotStory, BotGossipTalk>
    {
        [BotStory.Died] = new(
            [
                new("somebody be nice to {who}, a {foe} got them {ago}", "poor {who}", "happens to the best", "sending <food>", "o7", "in {where}?"),
                new("{who} went down fighting a {foe}. respect for trying", "o7", "did it work", "the {foe} was not that impressed", "brave", "next time then")
            ],
            [
                new("{who} died to a {foe} in {where}. a {foe}!", "<laugh>", "it can happen", "dont laugh, you did that <when>", "were they afk", "poor {foe}, now it has to live with that"),
                new("saw {who} on the ground in {where} {ago}. again", "again?", "maybe they like it there", "did you help", "thats their spot", "leave them alone"),
                new("{foe} 1, {who} 0", "<laugh>", "rematch?", "you keep score?", "be nice", "what is your score {name}")
            ]),
        [BotStory.LevelUp] = new(
            [
                new("gz to {who}, level {what}", "gz {who}", "gz!", "that was fast", "well earned", "already?"),
                new("{who} is {what} now, they grow up so fast", "gz", "i remember them at level 5", "proud", "and we are getting old")
            ],
            [
                new("how is {who} level {what} already, do they ever sleep", "no", "jealous?", "its called playing the game", "i wonder that too", "you are just slow {name}"),
                new("{who} hit {what} and still pulls everything in sight", "thats how you get to {what}", "<laugh>", "true", "leave them be")
            ]),
        [BotStory.BossDown] = new(
            [
                new("{who} was there when {what} went down. legend", "gz {who}", "<wow>", "was it close", "who else was there", "i want in next time"),
                new("heard {who} and the others killed {what} {ago}", "gj", "about time somebody did", "well played", "any loot?")
            ],
            [
                new("{who} helped kill {what} and now we will hear about it for days", "let them have it", "gz to them though", "you are just jealous", "<laugh> true", "did you kill it?"),
                new("ask {who} who did the work at {what}. then ask somebody who was there", "drama", "ouch", "who did?", "it is dead, who cares")
            ]),
        [BotStory.DungeonCleared] = new(
            [
                new("{who} cleared {what} {ago}. good run i heard", "gj", "with whom", "i need a group like that", "nice one"),
                new("if you want to see {what}, ask {who}, they just did it", "good to know", "is it hard", "will do", "or read a map")
            ],
            [
                new("{who} says {what} was easy. sure", "maybe it was", "<laugh>", "i saw the repair bill", "it is easy", "you were not there {name}"),
                new("i bet {who} got carried through {what}", "mean", "someone has to be carried", "so what", "do you want to be carried too", "it was a group, thats the point")
            ]),
        [BotStory.PackSold] = new(
            [
                new("saw {who} hauling a pack to {where}. hard worker", "true", "respect", "that is a long walk", "did you help carry", "future rich person"),
                new("{who} knows how to run packs, {where} every time", "i should follow them", "smart", "is the price good there?", "teach us {who}")
            ],
            [
                new("{who} sold a pack in {where} and took the whole road for it", "roads are for that", "<laugh>", "you could have walked around", "same thing <when>", "jealous of the gold?"),
                new("of course {who} sells in {where}, that is why the price is <bad>", "thats how prices work", "then go somewhere else", "i sell there too, sorry", "blame the market")
            ]),
        [BotStory.HouseBuilt] = new(
            [
                new("did you see what {who} built? looks <good>", "where", "yes, i want one", "i am a bit jealous", "invite us {who}", "nice spot too"),
                new("{who} has a house now, gz", "gz {who}", "party there?", "about time", "i still live in a bag")
            ],
            [
                new("{who} built right where i wanted to build", "too slow", "there is more land", "say hi to your neighbor", "that hurts", "you had <while> to do it"),
                new("the house of {who} is <bad> to look at. sorry", "i like it", "wait until you see mine", "taste is a thing", "<laugh>", "at least they have one")
            ]),
        [BotStory.GoalReached] = new(
            [
                new("{who} finally got the {what}, gz", "gz {who}", "saved long enough", "well earned", "i want one too", "looks good on them"),
                new("this is what saving gets you, {who} has a {what} now", "inspiring", "i have <many> silver", "gz", "how long did it take")
            ],
            [
                new("{who} bought a {what}. must be nice to have money", "they saved for it", "you spent yours on <food>", "jealous?", "it is nice", "ask for a loan"),
                new("now {who} will show that {what} to everybody. twice", "i would too", "<laugh>", "let them enjoy it", "saw it already", "thats what its for")
            ])
    };

    /// <summary>About a guild</summary>
    public static readonly BotGossipTalk Guild = new(
        [
            new("{club} is a <good> guild, just saying", "are you in it?", "true", "agree, nice people", "i know better ones", "did they pay you"),
            new("every time i meet somebody from {club} they are nice", "same here", "you met the right ones", "thats how it should be", "i will keep that in mind"),
            new("{club} is getting big lately", "good for them", "saw that too", "bigger is not better", "they deserve it", "are they recruiting?"),
            new("respect to {club}, they stick together", "true", "thats what a guild is for", "o7 {club}", "wish mine did that", "{day} is their day"),
            new("if i ever change guilds it would be {club}", "do it", "traitor", "why them", "they would say no to you", "good choice"),
            new("somebody from {club} walked me home <when>. <good> people", "aww", "were you lost", "lovely", "where can i get that"),
            new("{club} never starts drama. i like that", "boring but true", "thats rare", "dont jinx it", "best kind of guild"),
            new("who leads {club}? they do a <good> job", "no idea but agreed", "somebody with patience", "write them a letter", "true, always organized")
        ],
        [
            new("{club} again. they think they own {zone}", "do they not?", "ignore them", "what did they do", "<laugh> right?", "they are ok if you talk to them"),
            new("is it just me or does {club} recruit everybody with two legs", "two is a strict rule", "they did not ask me", "every guild does", "<laugh>", "they took me with one"),
            new("{club} talks a lot and shows up never", "ouch", "true", "they showed up <when>", "and your guild?", "somebody had to say it"),
            new("grouped with two from {club} <when>. never again", "that bad?", "what happened", "bad day maybe", "they are not all like that", "i warned you"),
            new("{club}, more names than people", "<laugh>", "quantity over quality", "at least they have names", "be nice", "harsh"),
            new("somebody tell {club} that the mailbox is not a parking lot", "please", "it was one time", "every {day}", "you could walk around", "its a <mount> meeting"),
            new("my guild would beat {club} any day", "prove it", "at what", "bring <food>, i want to watch", "sure sure", "on which day"),
            new("i left a group because half of it was {club}", "drama", "why", "your loss", "i would have stayed", "understandable"),
            new("{club} is overrated", "who rates them", "finally", "says who", "have you met them", "better than no guild")
        ]);

    /// <summary>What somebody answers who reads something nice about itself. {name} said it.</summary>
    public static readonly IReadOnlyList<string> SelfPraised =
    [
        "aww <thanks> {name}", "stop it, im blushing", "{name} you are too kind", "i can read this you know. go on", "who paid you {name}", "<thanks>, that made my {day}",
        "right back at you {name}", "i just do my job", "<laugh> <thanks> {name}", "saving this message"
    ];

    /// <summary>What somebody answers who reads something bad about itself. {name} said it.</summary>
    public static readonly IReadOnlyList<string> SelfBlamed =
    [
        "i can read this {name}", "wow ok", "thats not how it was", "say that to my face {name}", "i am right here", "noted {name}. noted", "you should talk {name}", "it was lag", "and proud of it",
        "ok that one is fair", "rude but true", "duel me {name}", "i knew it was you who hates me", "sorry about that, wont happen again. probably"
    ];

    /// <summary>What a member answers to something nice about the guild</summary>
    public static readonly IReadOnlyList<string> MemberPraised =
    [
        "<thanks> from all of {club}", "{club} says hi {name}", "we try", "thats going into our guild chat", "we have our moments", "come visit us {name}", "proud to be in {club}"
    ];

    /// <summary>What a member answers to something bad about the guild</summary>
    public static readonly IReadOnlyList<string> MemberBlamed =
    [
        "careful, {club} reads this", "hey, thats my guild", "you dont know us {name}", "{club} is fine, you are the problem", "jealous?", "say that in {zone} {name}", "we love you too {name}",
        "ok some of us are like that. not me", "come and say hi before you judge {name}", "i will tell the others you said that"
    ];

    /// <summary>
    /// Whether a bot thinks well of somebody. It never changes its mind.
    /// </summary>
    /// <param name="judge">Name of the bot, or of its guild when that is what counts</param>
    /// <param name="subject">Name of who or what it judges</param>
    /// <param name="negativePercent">How many of all opinions are bad ones</param>
    public static bool Likes(string judge, string subject, int negativePercent) => BotPersonas.Roll($"{judge}>{subject}", 83) >= negativePercent;
}
