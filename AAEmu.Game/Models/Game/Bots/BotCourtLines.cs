using AAEmu.Game.Models.Game.Crime;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What a bot in the dock says about the charge</summary>
public enum BotPlea
{
    Innocent,
    Guilty
}

/// <summary>A question of the jury with the answers that fit it</summary>
/// <param name="Asks">Ways to ask it</param>
/// <param name="Denies">Answers of a defendant who claims to be innocent</param>
/// <param name="Admits">Answers of a defendant who admits it</param>
/// <param name="Keys">Words that show a player means the same question</param>
public record BotCourtQuestion(IReadOnlyList<string> Asks, IReadOnlyList<string> Denies, IReadOnlyList<string> Admits, IReadOnlyList<string> Keys)
{
    public IReadOnlyList<string> Answers(BotPlea plea) => plea == BotPlea.Guilty ? Admits : Denies;
}

/// <summary>
/// What defendant and jury say in trial chat. {what} is the stolen thing, {victim} who it was done to, {zone} where it
/// happened, {count} the number of crimes when there is more than one and {name} the defendant.
/// Whoever denies a theft was only passing by. Whoever denies a murder or an assault was attacked first.
/// </summary>
public static class BotCourtLines
{
    /// <summary>The first words of the defendant</summary>
    public static IReadOnlyList<string> Opening(CrimeKind kind, BotPlea plea) => (kind, plea) switch
    {
        (CrimeKind.Theft, BotPlea.Innocent) =>
        [
            "i am innocent. i never touched the {what}", "not guilty. i walked past that farm, thats all", "innocent. somebody else took the {what} from {victim}",
            "not guilty. yes i was in {zone}, no i did not steal anything", "innocent. i grow my own, why would i need the {what} of {victim}",
            "i did not steal the {what}. i was just there when it was already gone", "not guilty, members of the jury. i am a farmer, not a thief"
        ],
        (CrimeKind.Theft, BotPlea.Guilty) =>
        [
            "guilty. i took the {what} from {victim}", "ok it was me. the {what} was ready and nobody was around", "i wont lie to you, i stole the {what}",
            "guilty. i saw the {what} in {zone} and i was weak", "yes, i took what wasnt mine. guilty", "guilty. {victim}, if you read this, the {what} was very good",
            "i did it. i stole and i got caught"
        ],
        (CrimeKind.Murder, BotPlea.Innocent) =>
        [
            "not guilty. {victim} came at me first", "innocent. i defended myself, thats not murder", "not guilty. {victim} attacked me in {zone} and i was faster",
            "innocent. it was me or {victim}", "it was self defense, i am innocent", "not guilty. ask {victim} who started it"
        ],
        (CrimeKind.Murder, BotPlea.Guilty) =>
        [
            "guilty. i killed {victim}", "yes i killed {victim} in {zone}. i am not proud of it", "guilty of murder. i lost my temper",
            "it was me. {victim} never saw it coming", "guilty. i have no excuse", "i did it. i killed {victim} and i would like to get this over with"
        ],
        (CrimeKind.Assault, BotPlea.Innocent) =>
        [
            "not guilty. {victim} swung first", "innocent. i only hit back", "not guilty, i was the one who got attacked",
            "innocent. {victim} started it in {zone}, i ended it", "i am innocent. since when is hitting back a crime"
        ],
        (CrimeKind.Assault, BotPlea.Guilty) =>
        [
            "guilty. i hit {victim}", "yes i hit {victim}. once. maybe twice", "guilty, i started that fight in {zone}",
            "it was me. {victim} stood in my way", "guilty of assault. it was a bad day"
        ],
        (_, BotPlea.Innocent) => ["i am innocent", "not guilty", "innocent. i did nothing wrong", "not guilty, there must be a mistake"],
        _ => ["guilty", "i did it, guilty", "guilty. i wont waste your time", "ok, it was me"]
    };

    /// <summary>What the defendant adds when there is more than one crime on record</summary>
    public static IReadOnlyList<string> TheOthers(BotPlea plea) => plea == BotPlea.Guilty
        ?
        [
            "and yes, the rest of that list is me too", "all {count} of them, i did it", "the other things on my record are true as well", "same for the rest. {count} in total, i counted"
        ]
        :
        [
            "and the rest of that list is wrong too", "{count} reports and every one of them is a mistake", "same for the other things on that list, not guilty",
            "i dont know who wrote that record but its not fair"
        ];

    private static readonly IReadOnlyList<BotCourtQuestion> s_theft =
    [
        new(["why steal when you can plant your own", "why did you take it", "why the {what}, of all things"],
            ["i do plant my own, thats what i am telling you", "i had no reason to. my farm is full", "there is no why. i didnt take it"],
            ["no land, no labor, no patience", "it was right there. fully grown", "i needed it for a trade pack", "i was short on gold", "honestly? it was easy"],
            ["why", "reason"]),
        new(["did you take the {what} from {victim}, yes or no", "did you steal the {what}", "so did you take it or not"],
            ["no", "no. it was gone when i got there", "no, i swear", "i looked at it. looking is not stealing"],
            ["yes", "yes. it took me three seconds", "i did, yes", "yes, and i would like to say sorry"],
            ["take", "took", "taken", "steal", "stole", "stolen", "touch", "touched", "thief", "theft"]),
        new(["whose footprints are those next to the {what} then", "how do you explain the footprints", "the footprints match your boots. explain that"],
            ["everybody wears those boots", "i walked by, of course there are footprints", "i left footprints, not a hole in the farm", "half of {zone} walks through there"],
            ["mine. i should have worn other shoes", "those are mine, yes", "i forgot about the footprints", "i cant explain them away, they are mine"],
            ["footprint", "footprints", "prints", "evidence", "proof", "boots", "shoes", "explain"]),
        new(["what were you doing in {zone}", "why were you on that farm at all", "what were you doing there"],
            ["questing, like everybody", "taking a shortcut", "on my way to the mailbox", "looking for a free spot to plant"],
            ["looking for crops nobody was watching", "walking from farm to farm. you know how it goes", "i was there to steal, what else"],
            ["where", "doing", "there", "farm", "zone"]),
        new(["where is the {what} now", "what did you do with the loot", "do you still have it"],
            ["ask whoever took it", "how would i know, i dont have it", "check my bags. go on"],
            ["sold it", "gone. i used it for crafting", "in my warehouse, i think", "i put it in a trade pack"],
            ["now", "loot", "sell", "sold", "eat", "ate", "bag", "bags"]),
        new(["would you pay {victim} back", "are you going to pay for it at least", "will {victim} get anything back"],
            ["for something i didnt do? no", "i feel for {victim}, but i dont owe them anything", "let the real thief pay"],
            ["yes. tell {victim} to whisper me", "if i get out early, yes", "with what gold", "i will bring back two of everything"],
            ["pay", "refund", "gold", "give", "owe"]),
        new(["do you know what it is like to come home to an empty farm", "do you know how much labor goes into that"],
            ["i do. it happened to me, thats why i would never do it", "yes. somebody robbed me too and nobody went to court for it"],
            ["i do. i am sorry about that part", "i didnt think about it. now i do"],
            ["labor", "empty", "home"])
    ];

    private static readonly IReadOnlyList<BotCourtQuestion> s_murder =
    [
        new(["why did you kill {victim}", "why did it have to end like that"],
            ["because i was attacked, thats why", "i had no choice", "because i like being alive"],
            ["we had a fight about a mob", "wrong place, wrong time", "i wanted to see if i could", "{victim} looked at me funny", "i was angry. there is no better reason"],
            ["why", "reason"]),
        new(["did you kill {victim}, yes or no", "did you do it"],
            ["in self defense, yes. thats not the same as murder", "i defended myself. thats all i did", "i hit back. what was i supposed to do"],
            ["yes", "i did", "yes. it was me", "yes. nobody else was there"],
            ["kill", "killed", "murder", "murdered", "murderer", "slay", "last"]),
        new(["who attacked first", "who started it"],
            ["{victim} did. i was just standing there", "not me. i got hit first", "i was attacked, i swear"],
            ["i did", "i started it", "me. i could tell you something else but that would be a lie"],
            ["defense", "defence", "first", "started", "start", "attacked", "attack"]),
        new(["what were you doing in {zone} with your weapon out", "why did you have your weapon out"],
            ["there are monsters out there, everybody has a weapon out", "questing. then somebody hit me in the back"],
            ["waiting for somebody to come along", "looking for trouble. i found it", "following {victim}, if you must know"],
            ["where", "doing", "there", "weapon", "zone"]),
        new(["thats a lot of blood for an accident", "how do you explain all that blood", "the bloodstain tells another story"],
            ["i never said accident. i said i was attacked", "some of that blood is mine", "thats what happens when somebody jumps you"],
            ["i cant explain it. it was me", "it wasnt an accident", "yeah. it got out of hand"],
            ["blood", "bloodstain", "evidence", "proof", "explain", "accident"]),
        new(["do you feel sorry for {victim}", "what would you say to {victim}", "any words for {victim}"],
            ["i am sorry it came to that. i am still not guilty", "i would say dont attack people", "sorry, but next time leave me alone"],
            ["i would say sorry", "yes. nobody deserves that", "a bit", "sorry {victim}. really"],
            ["sorry", "regret", "remorse", "apologize", "apology", "say"])
    ];

    private static readonly IReadOnlyList<BotCourtQuestion> s_assault =
    [
        new(["why did you hit {victim}", "what was the fight about", "why couldnt you just walk away"],
            ["because {victim} hit me", "i tried to walk away. it got me hit in the back"],
            ["it was about a mob. i know, i know", "i dont even remember", "i was in a mood", "{victim} was in my spot"],
            ["why", "reason", "about"]),
        new(["did you hit {victim}, yes or no", "did you do it"],
            ["only after i got hit", "i hit back, that is allowed", "i defended myself"],
            ["yes", "yes, a few times", "i did", "yes. i stopped counting"],
            ["hit", "hurt", "punch", "assault", "beat", "many"]),
        new(["who swung first", "who started it"],
            ["{victim}", "not me", "i got hit first, i swear"],
            ["me", "i did", "i started it, yes"],
            ["first", "started", "start", "swung", "defense", "defence", "attacked", "attack"]),
        new(["are you sorry about {victim}", "what would you say to {victim}", "did you say sorry at least"],
            ["sorry for hitting back? no", "we should both say sorry", "i am sorry it got that far"],
            ["i am sorry, yes", "sorry {victim}", "i will buy {victim} a drink"],
            ["sorry", "regret", "remorse", "apologize", "apology", "say"])
    ];

    /// <summary>What goes with every crime</summary>
    private static readonly IReadOnlyList<BotCourtQuestion> s_common =
    [
        new(["how do you plead", "guilty or not guilty", "are you guilty, simple question"],
            ["not guilty", "innocent", "not guilty. write that down", "innocent and i stay with it"],
            ["guilty", "guilty, i said it", "guilty. sorry"],
            ["guilty", "innocent", "plead", "confess", "admit"]),
        new(["why should we believe you", "why should i trust you"],
            ["because its the truth", "because pleading guilty would have been easier", "look at me. is this the face of a criminal", "you dont have to like me, just look at the facts"],
            ["because nobody makes this up about themselves", "i just admitted it, what more do you want"],
            ["believe", "trust", "truth", "lie", "lying", "liar", "honest"]),
        new(["did anybody see it", "can anybody confirm that", "do you have a witness"],
            ["nobody who would come to court for me", "there was a goose. it wont talk", "i wish. i was alone", "sadly no. thats my whole problem"],
            ["whoever reported me, i guess", "no need for a witness, i am telling you myself"],
            ["witness", "witnesses", "alibi", "confirm", "anybody", "anyone", "saw", "seen"]),
        new(["will you do it again", "will we see you here again", "what happens when we let you go"],
            ["i never wanted any of this", "you will never see me here again", "i go home and keep to myself"],
            ["no. i learned my lesson", "i will try not to", "i cant promise anything. ok, i promise", "never again. this chair is awful"],
            ["again", "promise", "future", "go", "free"]),
        new(["what do you think you deserve", "how long should we send you away", "what would you do in our place"],
            ["zero minutes and an apology", "i would let me go", "i deserve to go home", "i would send me home and close the file"],
            ["a few minutes. not hours please", "whatever you think is fair", "be gentle, its my first confession", "enough to think about it, not more"],
            ["deserve", "long", "sentence", "minutes", "jail", "prison", "place"]),
        new(["{count} entries on your record. all of them a mistake?", "your record has {count} crimes on it. is that a mistake too"],
            ["yes, every one", "people see me and write reports. thats all it is", "i would like to know who wrote those"],
            ["no. they are all mine", "no. i had a bad week", "no mistake. i cant even remember half of them"],
            ["record", "list", "others", "other", "crimes", "reports"]),
        new(["are you sorry", "do you regret anything"],
            ["i regret walking past there", "sorry for what", "i am sorry that i have to sit here"],
            ["yes. really", "yes, and not only because i got caught", "i do regret it"],
            ["sorry", "regret", "remorse", "apologize", "apology"])
    ];

    private static readonly IReadOnlyList<string> s_denies =
        ["like i said, i am not guilty", "i told you what happened", "i stay with what i said. not guilty", "i have nothing to hide", "i dont know what else to tell you, i am innocent"];

    private static readonly IReadOnlyList<string> s_admits =
        ["like i said, it was me", "i have no excuse", "i did it, what else is there to say", "i already admitted it", "no more excuses from me"];

    /// <summary>What a juror says to an answer</summary>
    public static IReadOnlyList<string> Remarks(BotPlea? plea) => plea switch
    {
        BotPlea.Innocent =>
        [
            "hm", "noted", "not sure i buy that", "thats what they all say", "ok, thats a point", "if you say so", "i almost believe you", "the record says something else", "fair enough"
        ],
        BotPlea.Guilty =>
        [
            "at least you are honest", "noted", "thanks for being honest", "wow. ok", "that makes it easier for us", "i respect that", "honest answer, bad idea"
        ],
        _ => ["noted", "hm", "ok", "i will think about that", "interesting", "right", "ok, writing that down"]
    };

    /// <summary>What a juror says when the defendant does not answer</summary>
    public static readonly IReadOnlyList<string> NoAnswer =
        ["no answer. noted", "silence is an answer too", "hello? {name}?", "ok, no comment then", "the defendant has nothing to say", "writing down that you said nothing"];

    /// <summary>The last words of the defendant before the jury votes</summary>
    public static IReadOnlyList<string> Closing(BotPlea plea) => plea == BotPlea.Guilty
        ?
        [
            "i did it and i am sorry. thats all", "please be fair with me", "i was honest with you, remember that when you vote", "i will take what i get",
            "no more excuses. do what you have to do", "sorry {victim}. sorry everybody", "short sentence please, i have crops waiting"
        ]
        :
        [
            "i am innocent. please let me go home", "you have nothing on me. vote innocent", "i trust the jury. not guilty", "look at the facts, not at the shouting in chat",
            "if you jail me you jail the wrong one", "thats all i have to say. i am not guilty", "vote with your heart. and vote innocent"
        ];

    /// <summary>
    /// The questions about a crime of its own, without those that go with every crime
    /// </summary>
    public static IReadOnlyList<BotCourtQuestion> About(CrimeKind kind) => kind switch
    {
        CrimeKind.Theft => s_theft,
        CrimeKind.Murder => s_murder,
        CrimeKind.Assault => s_assault,
        _ => []
    };

    public static IReadOnlyList<BotCourtQuestion> Common => s_common;

    public static BotCourtQuestion HowDoYouPlead => s_common[0];

    /// <summary>
    /// What a defendant answers to somebody who writes in trial chat
    /// </summary>
    /// <returns>Null when it was no question to the defendant</returns>
    public static IReadOnlyList<string> AnswersTo(string message, CrimeKind kind, BotPlea plea)
    {
        if (string.IsNullOrWhiteSpace(message))
            return null;

        var words = BotChatLines.Words(message);
        var meant = About(kind).Concat(s_common).FirstOrDefault(question => words.Overlaps(question.Keys));
        if (!message.Contains('?') && (meant == null || !words.Overlaps(s_addresses)))
            return null;

        return meant?.Answers(plea) ?? (plea == BotPlea.Guilty ? s_admits : s_denies);
    }

    /// <summary>Without a question mark one of these shows that a line is meant for the defendant</summary>
    private static readonly IReadOnlyList<string> s_addresses =
        ["you", "your", "u", "why", "where", "did", "how", "what", "who", "defendant", "plead", "confess", "explain"];
}
