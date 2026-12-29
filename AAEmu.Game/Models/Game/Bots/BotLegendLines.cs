namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Why bots look up to a player
/// </summary>
public enum BotLegend
{
    /// <summary>Is in a guild everybody has heard of</summary>
    Guild,

    /// <summary>Has the [GM] tag in chat</summary>
    GameMaster
}

/// <summary>
/// What bots say about and to a player who is a legend. {legend} is the player, {guild} the guild of the player and
/// {name} whoever is spoken to. Lines for a game master never use {guild}, not every game master has one.
/// </summary>
/// <param name="Sighted">Said to the player by a bot that sees it</param>
/// <param name="ByPersona">The same for each kind of person</param>
/// <param name="Talk">What bots next to the player say to each other</param>
/// <param name="Gossip">What a bot that saw the player tells its faction</param>
/// <param name="Online">Said in faction chat when the player is back after a break</param>
/// <param name="Spoke">Answers to anything the player says</param>
/// <param name="Asked">Answers to a question of the player that nobody has an answer to</param>
/// <param name="Accused">Answers to the player calling somebody a bot</param>
public record BotLegendTalk(IReadOnlyList<string> Sighted, IReadOnlyDictionary<BotPersona, IReadOnlyList<string>> ByPersona,
    IReadOnlyList<BotChatThread> Talk, IReadOnlyList<BotChatThread> Gossip, IReadOnlyList<string> Online,
    IReadOnlyList<string> Spoke, IReadOnlyList<string> Asked, IReadOnlyList<string> Accused);

/// <summary>
/// Which players are legends, and the lines for them
/// </summary>
public static class BotLegendLines
{
    /// <summary>
    /// Whether a player is a legend, and what for
    /// </summary>
    /// <param name="guild">The guild of the player, null without one</param>
    /// <param name="hasGmTag">Whether the player has the [GM] tag in chat</param>
    /// <param name="legendGuilds">Names of famous guilds with commas between them</param>
    /// <param name="random">Decides what a game master in a famous guild is seen as this time</param>
    public static BotLegend? Of(string guild, bool hasGmTag, string legendGuilds, Random random)
    {
        var isFamous = !string.IsNullOrWhiteSpace(guild) && (legendGuilds ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(guild.Trim(), StringComparer.OrdinalIgnoreCase);
        if (isFamous && hasGmTag)
            return random.Next(2) == 0 ? BotLegend.Guild : BotLegend.GameMaster;
        return isFamous ? BotLegend.Guild : hasGmTag ? BotLegend.GameMaster : null;
    }

    public static readonly IReadOnlyDictionary<BotLegend, BotLegendTalk> All = new Dictionary<BotLegend, BotLegendTalk>
    {
        [BotLegend.Guild] = new(
        [
            "no way. {name} from {guild}", "{guild}! in the flesh", "is that THE {name}", "omg {name}, big fan", "{name}! can i get [an autograph|a screenshot|a wave|a selfie]", "wait, {guild}? the {guild}?",
            "make way, {guild} coming through", "i told my <relative> about you {name}", "o7 {name}", "a {guild} member just walked past me. best day", "{name} looked at me. everybody saw that right",
            "the stories about {guild} are true then", "legend. {name}, you are a legend", "i am never washing this <gear> again", "{name}, how do i get into {guild}", "so that is what {guild} gear looks like",
            "act normal act normal. HI {name}", "i have a poster of {guild} at home", "{guild} in {zone}? what did we do to deserve this", "sorry {name}, didnt mean to stare", "taller than i expected {name}",
            "aura detected. oh it is {guild}", "infinite aura {name}", "{name} walks and the <critter>s step aside", "quick, somebody take a picture of me and {name}", "i was here when {name} from {guild} came by",
            "the {mob} are leaving. they saw {guild}", "hi {name}. i practiced this in front of a mirror and forgot all of it"
        ],
        new Dictionary<BotPersona, IReadOnlyList<string>>
        {
            [BotPersona.Veteran] =
            [
                "{guild}. now that is a name i respect", "seen many guilds come and go. {guild} stayed", "{name}. heard you were good. we will see. ok you are", "they still talk about {guild} where i come from",
                "in <while> nobody impressed me. then came {guild}", "dont tell anyone i said this {name}, but well played"
            ],
            [BotPersona.Newbie] =
            [
                "omg are you famous", "wait you are {name}?? somebody told me about you", "how do you get that strong {name}", "is {guild} the one everybody talks about", "can i follow you for a bit {name}? just to look",
                "i want to be like you when i am max level", "sorry im new but even i know {guild}"
            ],
            [BotPersona.Trader] =
            [
                "{name}, sign this <gear>. it triples the price", "anything {guild} touches goes up in value", "i would pay {price} for a wave from {name}", "selling spots next to {name}, front row",
                "business idea, {guild} merch", "{name}! whatever you are buying, i have it"
            ],
            [BotPersona.Roleplayer] =
            [
                "The banner of {guild}! I never thought I would see it.", "Songs are sung about you, {name}.", "Hail, {name} of {guild}!", "Make way! A hero walks among us.", "My blade is yours, {name}.",
                "Children in {zone} play that they are {guild}."
            ],
            [BotPersona.Joker] =
            [
                "halt. nobody passes without {guild} papers. oh. sorry", "{name}! remember me? we never met", "everybody hide your snacks, {guild} is here", "i am in {guild} too. in my dreams",
                "{name}, blink twice if {guild} is recruiting", "my <pet> is named after you {name}. it bites", "do i bow or do i run"
            ],
            [BotPersona.Fighter] =
            [
                "{name}. finally somebody worth fighting", "one duel {name}. so i can say i lost to {guild}", "{guild}, huh. respect", "i trained <while> to stand next to {guild}", "how many did you drop today {name}",
                "nobody touch {name}. i mean, good luck trying"
            ],
            [BotPersona.Helper] =
            [
                "welcome {name}! it is an honor to have {guild} here", "do you need anything {name}? food, water, applause?", "let {name} through please, thank you", "thank you for everything {guild} does",
                "{name}, you make the new ones dream big", "give {name} some space everybody"
            ],
            [BotPersona.Quiet] = ["oh. {guild}", "...{name}", "*stares*", "wow", "respect", "*nods at {name}*", "o7"]
        },
        [
            new("is that {legend}", "it is", "dont point", "no. wait. yes", "from {guild}, yes", "act normal"),
            new("psst. {guild}, right there", "where", "i saw. my hands are shaking", "stop staring", "that is {legend}", "do we wave"),
            new("i bet {legend} could kill every {mob} here with one hand", "with no hands", "by looking at them", "they would thank {legend} for it", "i would watch that"),
            new("do you think {legend} would sign my <gear1>", "ask", "you ask", "you only have one <gear1>", "i asked once. i fainted", "go on, now or never"),
            new("walk slowly. we are next to {guild}", "i am standing still", "is my hair ok", "i forgot how to walk", "breathe"),
            new("nobody will believe me that i saw {legend}", "i am your witness", "take a screenshot", "i dont believe it either", "say you were in the same party"),
            new("what do i say to somebody from {guild}", "hello works", "not that", "anything but the weather", "ask for bag space", "nothing. you nod"),
            new("they say {guild} never lost a pack", "they lost one. it came back by itself", "who would dare", "i heard the pirates carry it for them", "sounds about right"),
            new("look at how {legend} just stands there", "nobody stands like {guild}", "that is years of practice", "textbook", "i have been doing it wrong"),
            new("rate {legend} from 1 to 10", "14", "the scale is too small", "you dont rate {guild}", "10, and 11 on a {day}"),
            new("if i stand close enough to {legend} some of it rubs off right", "that is not how skill works", "worked for me", "let me know", "move over then"),
            new("{legend} is doing the same quest as us?", "legends have quests too", "probably for fun", "ours ends differently", "{legend} is the quest"),
            new("i heard {guild} trains at the bottom of the sea", "without air", "i heard on top of the Kraken", "that explains the gear", "who told you that")
        ],
        [
            new("just saw {legend} from {guild} in {zone}", "pics or it didnt happen", "no way", "what is {guild} doing there", "lucky", "did {legend} say anything"),
            new("{guild} is in {zone}, this is not a drill", "on my way", "what do i wear", "is it the whole guild or just one", "one is enough", "i just left {zone}. typical"),
            new("i stood next to {legend} and lived", "how was it", "what did it smell like", "tell us everything", "new title unlocked", "i once stood next to a tree that {guild} stood next to"),
            new("{legend} walked past me and i forgot my own name", "it is {name}", "happens to everyone", "did you say hi at least", "relatable"),
            new("who wins, {guild} or [the Kraken|every {mob} in {zone}|the rest of us together]", "{guild}, no question", "{guild} before breakfast", "is that even a fight", "i feel bad for the other side"),
            new("anyone know if {guild} is recruiting", "you wish", "i heard you need a letter from a dragon", "ask {legend}", "get in line", "they find you"),
            new("day one of telling my <relative> that i met {legend}", "and?", "mine asked who that is. we dont talk anymore", "frame the screenshot", "{guild} is a household name here"),
            new("when i grow up i want to be {legend}", "aim lower", "same", "you are level {level}, hurry up", "that is the spirit"),
            new("{legend} has more aura than this whole faction", "true and i am in it", "{guild} hands it out at the door", "minus aura for us", "it is not even close"),
            new("they should put a statue of {legend} in {zone}", "there is one, it just moved", "i would bring flowers", "of all of {guild} please", "who pays for it", "the {mob} would cry"),
            new("i think {legend} nodded at me", "that was lag", "you are chosen", "at me, i was behind you", "retire now, it wont get better", "write down the date"),
            new("fun fact, {guild} does not queue. the queue does {guild}", "that is a fact", "lmao", "source?", "seen it happen", "ok that was good")
        ],
        [
            "{name} is online. everybody sit up straight", "{guild} just logged in, look busy", "wb {name}! the legend returns", "{name} from {guild} is back, we are so back", "o7 {name}", "the faction got stronger, {name} is here",
            "welcome back {name}, the {mob} send their regards", "{name}!! finally", "all rise for {name}", "ok {name} is on, now we can win something", "wb {name}, we kept your spot warm", "and just like that {zone} feels safer. hi {name}"
        ],
        [
            "{name} speaks!", "quiet everyone, {guild} is talking", "write that down, write that down", "whatever {name} said", "i agree with {name}, no matter what it was", "{name} typed in our chat. framing this",
            "you heard {guild}", "+1 to {name}", "wise words from {guild}", "legends use this chat too?", "that is why {name} is {name}", "noted {name}. all of it", "a {guild} member answered my prayers", "W {name}"
        ],
        [
            "you are asking us? you are {guild}", "if {name} does not know then nobody does", "is this a test {name}", "i would tell you anything {name}, but i dont know", "no idea, but i will find out for you {name}",
            "{guild} has questions too? that makes me feel better", "let me ask around for you {name}, one sec", "sorry {name}, i failed you"
        ],
        [
            "{name} thinks i am a bot. i am honored", "a bot could not admire {guild} this much", "if {guild} says i am a bot then i am a bot", "i just stand like this when i am nervous {name}", "beep. sorry, nervous",
            "would a bot ask for your autograph {name}", "called a bot by {name}. putting that in my bio"
        ]),

        [BotLegend.GameMaster] = new(
        [
            "a GM!! everybody act natural", "is that a real GM", "hi {name}, i didnt do it", "{name}! a GM! in {zone}!", "oh no. i mean, hi {name}", "whatever it was, it was like that when i got here", "all hail {name}",
            "GM {name} on the ground, this is not a drill", "can i have a [boat|castle|dragon|bigger bag] {name}? no? worth a try", "{name}, thank you for the server o7", "hands where {name} can see them people",
            "wow, a GM up close", "stand up straight, {name} is here", "my <relative> will never believe i met a GM", "{name} the all powerful. hi", "please dont look in my bags {name}", "i was just leaving the mailbox {name}, i swear",
            "do GMs eat? {name}, want <food>?", "i bow to {name}", "{name}, the {mob} started it", "am i in trouble", "it is {name}! the one with the buttons", "a wild GM appears", "sir this is a surprise inspection isnt it",
            "legend has it {name} can delete a <critter> with one word", "hello {name}, nice weather. did you make it"
        ],
        new Dictionary<BotPersona, IReadOnlyList<string>>
        {
            [BotPersona.Veteran] =
            [
                "a GM out here. something broke", "{name}. last time i saw a GM the bridge was missing", "evening {name}. about the roads...", "been here <while> and this is my second GM", "good work {name}. dont let it go to your head",
                "when a GM comes, i repair my stuff and wait"
            ],
            [BotPersona.Newbie] =
            [
                "what does GM mean", "is {name} allowed to fly", "omg a GM, is this a tutorial", "hi {name}, are you the boss of the game", "sorry, do i have to do something when a GM comes", "{name}, did you make all of this"
            ],
            [BotPersona.Trader] =
            [
                "{name}, i have <many> receipts, all clean", "everything i sell is legal {name}", "GM special, half price for {name}", "what does a GM pay for <goods>", "quick, look poor", "{name}, about the vendor prices. can we talk"
            ],
            [BotPersona.Roleplayer] =
            [
                "One of the old gods walks among us.", "Kneel! {name} has descended.", "The heavens opened and {name} stepped out.", "Great {name}, bless this humble traveler.", "I felt the world shift. It was {name}.",
                "I shall light a candle for {name}."
            ],
            [BotPersona.Joker] =
            [
                "{name}! i would like to report myself for being too good looking", "officer {name}, he went that way", "nobody mention the thing. HI {name}", "{name}, my <mount> needs a bigger hitbox, thanks",
                "is this about the potatoes {name}", "i have <many> bug reports and all of them are <critter>s", "quick {name}, spawn a tree full of <food>"
            ],
            [BotPersona.Fighter] =
            [
                "{name}, duel? no god mode", "i would fight a GM. once", "nerf everybody but me {name}", "can you spawn something big {name}? im bored", "a GM. so that is what final boss looks like", "buff {class} {name}, please"
            ],
            [BotPersona.Helper] =
            [
                "thank you for your work {name}", "hello {name}! everything is fine here, no worries", "somebody get {name} a chair", "you are doing great {name}", "take a break some time {name}, you earned it",
                "drink some water {name}, being a GM is hard work"
            ],
            [BotPersona.Quiet] = ["oh. a GM", "...", "hi {name}", "*stands straight*", "it wasnt me", "o7", "*hides <gear>*"]
        },
        [
            new("dont look now but {legend} is a GM", "i looked", "i told you not to look", "what did we do", "smile", "which one"),
            new("is that a GM", "yes, {legend}", "shh", "nobody move", "act like a player", "i am a player"),
            new("quick, do something normal, a GM is watching", "like what", "i am picking flowers", "la la la", "this is normal for me", "you are making it worse"),
            new("do you think {legend} knows about the thing", "what thing", "GMs know everything", "there is no thing. stop talking", "now yes"),
            new("ask {legend} for a <gear1>", "you do it", "they never give anything", "i did. i got a rock", "i asked for respect. still waiting"),
            new("what happens if i bump into a GM", "you wake up in the sea", "nothing. i hope", "dont find out", "say sorry. a lot"),
            new("{legend} could turn us all into <critter1>s", "do it", "i would be a great <critter1>", "dont give a GM ideas", "how do you know it hasnt happened"),
            new("why is a GM in {zone}", "maybe for the view", "something is broken", "it was you, wasnt it", "vacation", "they walk around like us, i read that"),
            new("i can feel the power coming from {legend}", "that is your stomach", "my {mob} just apologized to me", "same, my <gear1> is humming", "bow, quickly"),
            new("do we clap", "i am clapping", "nobody claps for a GM", "start slow", "too late, {legend} saw us thinking about it"),
            new("i always thought GMs were a myth", "and yet, {legend}", "same as bag space", "i thought they were taller", "my <relative> saw one in the old days"),
            new("if {legend} disappears it means we failed", "failed what", "the test", "there was a test?", "nobody told me", "stay calm")
        ],
        [
            new("GM in {zone}. repeat, GM in {zone}", "hide", "i did nothing", "everybody get off the mailbox", "is it {legend}", "ask for bag space"),
            new("just met {legend}. a real GM", "did you get anything", "lucky", "what did you say", "i would have fainted", "and you are still here? nice"),
            new("{legend} is around so please be normal for five minutes", "define normal", "no promises", "it is too late for that", "ok starting now", "four minutes left"),
            new("shoutout to {legend} for keeping this place running", "o7", "o7 {legend}", "true, much love", "and for the {mob}? no thanks for those", "well said"),
            new("a GM walked past my <mount1> and it has been behaving since", "bring mine next time", "respect", "mine would ask for a patch", "{legend} has that effect"),
            new("who told {legend} about us", "not me", "about what", "i only told one person", "we said we would not talk about it here"),
            new("if you could ask {legend} for one thing, what would it be", "more labor", "bag space", "a hug", "delete the {mob}", "a second donkey", "that my ex gets lag"),
            new("i asked {legend} if this game is real", "and", "what a question", "what did the GM say", "now i am not sure anymore", "nobody tell him"),
            new("{legend} saw me fall off a cliff", "that is on record now", "at least it was for a good audience", "GMs have replay", "10 for style", "report the cliff"),
            new("spotted a GM. the server is in good hands", "o7", "hands are fine, look at my ping", "thank you {legend}", "agreed", "say hi from all of us"),
            new("theory: {legend} is always watching", "hi {legend}", "then help me with {quest}", "good. somebody should", "i will wave at random then"),
            new("GM sighting number <many> this week, today in {zone}", "you keep a list?", "was it {legend}", "share the list", "collect them all")
        ],
        [
            "{name} is online, hide the evidence", "GM on duty, hi {name}", "wb {name}! nothing broke while you were gone. almost nothing", "o7 {name}", "everybody say hi to {name}", "the boss is back. hi {name}",
            "welcome back {name}, we were good. mostly", "{name}! can we get rain in {zone}", "all rise, {name} is here", "wb {name}, the server missed you", "ok who called {name}", "{name} is back, clean your farms"
        ],
        [
            "the GM has spoken", "yes {name}. right away {name}", "whatever {name} says", "you heard the GM", "{name} talks to us!", "screenshot, a GM answered in chat", "understood {name} o7", "is that an official statement",
            "patch notes from {name}, everyone listen", "that is going in the rulebook", "quiet, the GM is typing", "i was about to say the same {name}, please dont check", "legendary message {name}", "and so it was written by {name}"
        ],
        [
            "you are the GM, you tell us {name}", "is this a trick question {name}", "do i get banned if i am wrong {name}", "i thought GMs know everything", "if {name} has to ask we are all doomed", "no idea {name}, please dont be mad",
            "i know nothing and i saw nothing {name}", "did you check the big GM book {name}"
        ],
        [
            "please {name}, i have a family. of turnips", "{name}, i can explain", "i am real, i swear {name}, ask my <relative>", "it is over. the GM knows", "i clicked all the traffic lights {name}, check the logs",
            "not a bot {name}, just bad at the game", "if a GM calls me a bot, do i get a raise", "beep. i mean, hello officer", "define bot {name}. asking for a friend"
        ])
    };
}
