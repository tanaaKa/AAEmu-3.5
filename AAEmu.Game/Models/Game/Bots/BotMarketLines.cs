namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// What bots write in the trade channel and in the one for finding a group when they really sell, need or plan something.
/// {wares} is what a bot wants to buy with the number of pieces, {b_role} and {c_role} are what the others can do in a group.
/// A line never promises something the bot does not do.
/// </summary>
public static class BotMarketLines
{
    /// <summary>A bot put something on the auction house</summary>
    public static readonly IReadOnlyList<BotDialogue> Selling =
    [
        .. BotDialogueLines.Adverts.Select(line => new BotDialogue("A " + line)),
        new("A wts {item}, {price}, its on the auction house", "B is that for all of it", "A <yes>"),
        new("A {item} on ah for {price}", "B bit much", "A its fair, look around"),
        new("A wts {item} again, {price} on ah", "B you sell a lot lately", "A i need the bag space"),
        new("A selling {item}, buyout is {price} on ah", "B i will have a look", "A <thanks>"),
        new("A put {item} up for {price}, first come first served", "B i was about to list mine", "A too slow"),
        new("A {item} is on the ah, {price}. you can also bid", "B bidding takes ages", "A so buy it"),
        new("A wts {item}. on ah, not haggling today", "B not even a little", "A no. it is {day}"),
        new("A who still needs {item}? ah, {price}", "B what is it good for", "A for selling", "C honest at least"),
        new("A {item}, {price}, on the auction house. going once", "B going twice", "C you two are weird")
    ];

    /// <summary>A bot looks for something that is not on the auction house</summary>
    public static readonly IReadOnlyList<BotDialogue> Wanted =
    [
        new("A wtb {wares}, paying up to {price}, just put it on ah"),
        new("A wtb {wares}! nothing on the ah, please list some"),
        new("A looking for {wares}, {price}. put it on the auction house and i take it"),
        new("A need {wares} for a craft or two, i check the ah for it, {price}"),
        new("A who can put {wares} on the ah? i have {price} here"),
        new("A buying {wares}, up to {price}"),
        new("A wtb {wares}, {price}. yes i looked, there is none on ah"),
        new("A does anybody farm {item}? i need some and i pay {price}"),
        new("A wtb {wares}, the ah has none i can afford", "B how much do you pay", "A {price}", "B hm, let me check my bags"),
        new("A wtb {wares}", "B price?", "A {price}, via ah", "B noted"),
        new("A still looking for {wares}", "B still?", "A still. {price} on ah and its yours"),
        new("A wtb {wares}, {price}", "B thats low", "A thats what i have"),
        new("A anyone selling {item}", "B check ah", "A i did, there is none for {price}"),
        new("A {price} for {wares}, list it and i buy it", "B when", "A next time i am at the auctioneer"),
        new("A wtb {wares}, last time was <while> ago", "B what do you need that for", "A secret", "C so its a mistake again")
    ];

    /// <summary>A bot bought something from {name}</summary>
    public static readonly IReadOnlyList<string> Bought =
    [
        "bought the {item} from ah, <thanks> {name}", "{name} <thanks> for the {item}, just what i needed", "that {item} on ah was mine, {price} well spent",
        "got the {item}. list more please {name}", "{name}, your {item} is sold. pleasure doing business", "finally {item} on the ah. bought",
        "just paid {price} for {item} and i would do it again", "whoever is looking for {item}, sorry, i was faster", "nice price on the {item} {name}"
    ];

    /// <summary>What a bot answers a player who sells what it looks for</summary>
    public static readonly IReadOnlyList<string> NeedsThat =
    [
        "{name} i need {item}! put it on the ah, i pay up to {price}", "{name} list the {item} on ah please, i have {price} for it", "{item}? yes please {name}. ah, up to {price}",
        "i have been looking for {item}, put it on the auction house for {price} {name}"
    ];

    /// <summary>What a bot answers a player who looks for what it has on the auction house</summary>
    public static readonly IReadOnlyList<string> SellsThat =
    [
        "{name} i have {item} on the ah for {price}", "{name} check the ah, my {item} is up for {price}", "mine is on ah {name}, {item}, {price}", "{item}? on the auction house, {price}, from me"
    ];

    /// <summary>What a bot answers a player who looks for what somebody else has on the auction house</summary>
    public static readonly IReadOnlyList<string> SeenThat =
    [
        "{name} there is {item} on the ah for {price}", "saw {item} on ah for {price} {name}", "{name} look at the ah, {item}, {price}"
    ];

    /// <summary>A leader looks for the bots that join it a moment later, by the number of voices</summary>
    public static readonly IReadOnlyDictionary<int, IReadOnlyList<BotDialogue>> Forming = new Dictionary<int, IReadOnlyList<BotDialogue>>
    {
        [2] =
        [
            new("A lfm {zone}, level {level} or close", "B {b_class} {b_level}, inv", "A inv sent"),
            new("A lf a {b_role} for {zone}", "B thats me", "A inviting"),
            new("A lfm for the {mob} here in {zone}", "B im in", "A inv on the way {b}"),
            new("A anyone up for a group in {zone}? grinding and quests", "B sure, {b_class} here", "A {b} inv"),
            new("A lfm {zone}. whisper me or say inv", "B inv", "A sent"),
            new("A tired of doing {zone} alone, who is with me", "B me", "A great, inv"),
            new("A lf1m {zone}, {b_role} preferred", "B {b_role} here, level {b_level}", "A perfect"),
            new("A who else is in {zone} and wants a party", "B i do", "A inv, where are you", "B close"),
            new("A lfm, {class} {level} leading, {zone}", "B do you know the way", "A mostly", "B good enough, inv")
        ],
        [3] =
        [
            new("A lfm {zone}, {class} {level} here, need a {b_role}", "B {b_role} here", "C {c_class} {c_level}, still room?", "A yes, inv both"),
            new("A lf2m {zone}", "B inv", "C me too please", "A both of you, inv sent"),
            new("A group for {zone} forming, whisper me or say inv", "B {b_class}, inv", "C {c_role} if you need one", "A always. sent"),
            new("A lfm {zone}, all classes, around level {level}", "B {b_level} ok?", "A <yes>", "C {c_level}?", "A also ok, inv"),
            new("A who wants to clean up {zone} with me", "B i do", "C is there loot", "A there is {mob} loot", "C hm ok inv"),
            new("A lfm quests and grind in {zone}", "B im around, inv", "C same", "A and off we go"),
            new("A lf a {b_role} and a {c_role}, {zone}", "B hi", "C hello", "A that was fast. inv")
        ]
    };

    /// <summary>A bot looks for a group and B, who leads one, takes it in, by the number of voices</summary>
    public static readonly IReadOnlyDictionary<int, IReadOnlyList<BotDialogue>> Joining = new Dictionary<int, IReadOnlyList<BotDialogue>>
    {
        [2] =
        [
            new("A {class} {level} lfg, {zone}", "B come with me, inv", "A <thanks>"),
            new("A lfg {zone}, {a_role}", "B i need one of those, inviting you", "A nice"),
            new("A anyone with a spot in {zone}?", "B here, just started one", "A inv please", "B sent"),
            new("A lfg, bored of fighting {mob} alone", "B same here, lets do it together", "A deal"),
            new("A {a_role} lfg", "B where are you", "A {zone}", "B me too, inv coming"),
            new("A does anybody need a {class} in {zone}", "B need is a big word, but come along", "A ill take it"),
            new("A lfg, i bring my own <food>", "B then you are hired, inv", "A easy")
        ],
        [3] =
        [
            new("A {class} {level} lfg in {zone}", "B making a group, inv", "C one more spot?", "B yes, you too {c}"),
            new("A lfg {zone}", "B i have room for two", "C make that one, inv me", "B inv {a} and {c}"),
            new("A {a_role} looking for group", "B {b_class} here, lets go", "C take me with you", "B sure, the more the better"),
            new("A anyone grouping in {zone}?", "B we could start one", "C we could, inv me", "B ok, inv for both"),
            new("A lfg, level {level}", "B {b_level} here, inv coming", "C {c_level}, also free", "B then you too"),
            new("A lfg, i am tired of running from {mob}", "B run towards them, with me", "C i want to see that, inv", "B all of you, inv sent"),
            new("A {class} would like a group", "B and a {b_class} would like a {class}", "C should i leave you two alone", "B no, inv for you as well")
        ]
    };

    /// <summary>A bot that has nobody near it looks for a group. Nobody can promise it one.</summary>
    public static readonly IReadOnlyList<BotDialogue> Alone =
    [
        new("A {class} {level} lfg, {zone}"),
        new("A lfg {zone}, {a_role}, just inv me"),
        new("A {a_role} {level} lfg. anything in {zone}"),
        new("A any group in {zone} with a free spot?"),
        new("A lfg, {class}, i follow and i dont talk back"),
        new("A looking for a party in {zone}, level {level}, inv me"),
        new("A {level} {class} would like some company in {zone}"),
        new("A anybody grinding {mob}? i would join"),
        new("A lfg {zone}", "B what level", "A {level}", "B too far from mine, good luck"),
        new("A {class} {level} lfg", "B good luck, its quiet today", "A i noticed"),
        new("A lfg, i am a {a_role}", "B finally somebody admits it", "A so inv?", "B im done for today, sorry"),
        new("A still lfg in {zone}", "B <while> already?", "A feels like it")
    ];

    /// <summary>The leader of an outing looks for more in its zone</summary>
    public static readonly IReadOnlyList<BotDialogue> Outing =
    [
        new("A lfm {event}, level {level}+, meeting in {zone}. whisper me or say inv"),
        new("A lfm {event}, we meet in {zone}, all classes from {level}"),
        new("A {event} group, still room, {level}+. say inv"),
        new("A need more people for {event}, {zone}, whisper me"),
        new("A lfm {event}", "B on my way", "A {zone}, dont be late"),
        new("A lf healers and everybody else for {event}", "B i come as everybody else", "A welcome"),
        new("A {event}, who else is coming? level {level} and up", "B me", "A inv when we go"),
        new("A lfm {event}, {level}+", "B is it hard", "A not with enough people", "B so it is hard"),
        new("A last call for {event}, meeting in {zone}", "B wait for me", "A run")
    ];

    /// <summary>What a bot writes when it goes to a player who looks for a group</summary>
    public static readonly IReadOnlyList<string> OnMyWay =
    [
        "{class} {level} here, coming to you {name}", "omw {name}, {role}", "{name} i am close, on my way", "wait there {name}, i am a {role} and i am coming", "me! walking over to you {name}",
        "{name} still need someone? im on my way", "{role} here, omw {name}"
    ];

    /// <summary>What a bot whispers a player who calls for a group</summary>
    public static readonly IReadOnlyList<string> Volunteer =
    [
        "{role} {level} here, inv", "hey, {class} {level}, inv me", "saw your call {name}, {role} {level}, still room?", "i am in, inv {role} {level}", "{class} {level}, free right now. inv?",
        "inv pls, {role} {level}", "{role} {level}, bored, inv me", "count me in {name}, {class} {level}", "{where}? inv me, {role} {level}", "i come along to {where}, {class} {level}, inv",
        "{role} for {where}, inv and i am on my way", "need a {role}? {level}, inv me"
    ];

    /// <summary>What a bot whispers a player who calls for others to fight the other side</summary>
    public static readonly IReadOnlyList<string> VolunteerPvp =
    [
        "pvp? inv, {role} {level}", "{class} {level}, ready to fight, inv", "yes finally some pvp, inv me {name}", "{role} {level} for the pvp, inv", "i am in, lets get some honor. {class} {level}",
        "inv me {name}, {role} {level}, i brought <food>", "{where} pvp? inv, {role} {level}", "going to {where} to fight? {class} {level}, inv me", "{role} {level}, inv, see you in {where}",
        "inv, i owe {where} some revenge", "{level} {role} here, i hit things. inv"
    ];

    /// <summary>What a bot tells its group when it has reached the zone they are going to</summary>
    public static readonly IReadOnlyList<string> Waiting =
    [
        "im in {where}, waiting for you", "here", "made it to {where}", "{where}, waiting", "i am there, take your time", "at {where}, come find me"
    ];

    /// <summary>What a bot whispers a player who answers its call for a group</summary>
    public static readonly IReadOnlyList<string> InviteMe =
    [
        "yes please, inv me", "nice, inv me {name}", "sure {name}, inv. im in {zone}", "<thanks> {name}, inv me and i come to you", "great, just invite me, {class} {level}"
    ];

    /// <summary>What a leader whispers a player when the group they wanted to join does not come about</summary>
    public static readonly IReadOnlyList<string> CalledOff =
    [
        "sorry {name}, the others are gone, no group for now", "group fell apart before it started, sorry", "sorry {name}, something came up, another time",
        "no group after all {name}, my bad"
    ];

    /// <summary>All conversations, for the tests</summary>
    public static IEnumerable<IReadOnlyList<BotDialogue>> All => [Selling, Wanted, .. Forming.Values, .. Joining.Values, Alone, Outing];
}
