using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Conversations that are written out from start to end, sorted by where they are held. Every channel has its own
/// subjects. In trade and group chat every deal is closed within the conversation, so nobody waits for an offer that
/// was never real.
/// </summary>
public static class BotDialogueLines
{
    /// <summary>Faction chat</summary>
    public static readonly IReadOnlyList<BotDialogue> Faction =
    [
        new("A what is everyone doing <when>", "B <job>", "C <job>, badly", "A thats the spirit {c}"),
        new("A i need a name for my <mount1>", "B {a} junior", "C <food>", "A {c} that is <very> good actually", "B mine was better"),
        new("A who here started as {class}", "B me", "C me, regret it", "B why regret", "C it looks easier on others", "A thats every class"),
        new("A is it me or is {zone} busier than usual", "B its the <critter1>s", "A since when do <critter1>s count as busy", "B since they brought friends"),
        new("A ok settle this. <food1> or <food2>", "B <food1>", "C <food2>, not even close", "B {c} we are done", "A i started something here"),
        new("A my {b} impression: brb", "B hey", "B ok that is fair", "C <laugh>"),
        new("A if you could keep one <thing1> forever, which one", "B my first one", "C the one i sold <when>", "A pain", "C i think about it every day"),
        new("A do you people run or ride", "B ride", "C run, i lost my <mount1>", "B how do you lose a <mount1>", "C it was <very> easy"),
        new("A serious question. what is the best looking <gear1>", "B the one you cant afford", "C whatever hides your face {b}", "B <wow>", "A i wanted a real answer"),
        new("A i have half an hour before work. what do i do", "B <job>", "C sleep", "A so <job> then"),
        new("A what was your first death", "B fell off something", "C a <critter1>", "B at what level", "C we dont need to talk about that"),
        new("A somebody wave at me, my day is <bad>", "B o/", "C o/ you got this {a}", "A <thanks>, that helped"),
        new("A {b} are you still in {zone}", "B still", "A how", "B quests. then more quests. then i got lost"),
        new("A i am at the point where i name my <critter1>s", "B you have <critter1>s?", "A they have me", "C log off {a}"),
        new("A how long until you had your first farm", "B <while>", "C i still dont", "A get one {c}, its worth it", "C with what money"),
        new("A today i learned you can sit on chairs", "B wait really", "C {b} how long have you been playing", "B dont"),
        new("A tier list of ways to travel, go", "B glider, boat, <mount1>, walking", "C you forgot falling", "B falling is a glider for poor people"),
        new("A i swear the {mob} in {zone} know my name", "B they talk about you", "A what do they say", "B that you hit like a <critter>"),
        new("A who else logs in just to check the farm", "B me every <while>", "C i set an alarm for it once", "A ok im not that far gone", "C give it time"),
        new("A does anyone else hum along to the music here", "B constantly", "C my <relative1> asked me to stop", "B did you", "C no"),
        new("A my <pet1> just walked over the keyboard", "B who won the fight", "A the <pet1>", "C recruit it"),
        new("A i want to try <job1>. any tips", "B start small", "C bring labor", "B and patience", "A so two things i dont have"),
        new("A hot take: {zone} is the prettiest zone", "B have you seen the others", "A <many>", "C it is nice in the morning though", "A see, {c} gets it"),
        new("A what do you listen to while you play", "B the game", "C rain sounds", "A you two are so calm", "B you?", "A loud. very loud"),
        new("A im giving up on <job1>", "B you started <when>", "A and it has been <bad>", "C stick with it, it pays off later", "A how much later", "C later"),
        new("A i saw a guy on a <mount1> fall into the sea", "B was he ok", "A he waved", "C that was me", "A <laugh> knew it"),
        new("A how do i get rid of a <critter1> that follows me", "B feed it", "C dont feed it", "A i fed it", "C then you own a <critter1> now"),
        new("A quick poll, stairs or jumping off", "B jumping off", "C stairs, i have <many> health", "B live a little", "C thats the plan, yes"),
        new("A anyone good with names? need one for a boat", "B floaty", "C unsinkable", "A you know how that ends {c}", "C second try then"),
        new("A day <many> without a rare drop", "B it is always the next one", "A you said that <when>", "B and it is still true"),
        new("A do you save your labor or spend it", "B spend, always", "C save, for what i dont know", "A ok so nobody has a plan", "B the plan is to spend it"),
        new("A i keep hearing noises in {zone}", "B thats the {mob}", "A it was singing", "B then i dont know"),
        new("A {b} wake up", "B im awake", "A you were standing there for <while>", "B i was thinking", "C about what", "B <food>"),
        new("A one word to describe {zone}", "B hills", "C bugs", "A the small ones or the other ones", "C both"),
        new("A i forgot why i logged in", "B daily quests", "C to talk to us", "A no, that was not it", "C rude"),
        new("A whats the oldest thing in your bags", "B a <gear1> from level 5", "C hope", "B that is deep {c}", "C and it takes up a slot"),
        new("A my <relative1> asked what i do all evening", "B what did you say", "A logistics", "C <laugh> technically true"),
        new("A who do i have to bribe for some rain", "B the clouds", "C {b}", "B i am not cheap", "A i have <many> potatoes", "B deal"),
        new("A i am going to be early to something for once", "B to what", "A not sure, i forgot", "C and there it is"),
        new("A was there always a tree there in {zone}", "B yes", "A i just ran into it", "C the tree says it was there first"),
        new("A level {level} and still scared of <critter1>s", "B everyone has something", "C mine is deep water", "B mine is mail", "A mail??", "B you never know what is in it"),
        new("A anyone here actually sleeping enough", "B no", "C <no>", "A ok good, just checking"),
        new("A who wants to hear a bad joke", "B no", "C yes", "A my repair bill", "B i said no"),
        new("A i am building a list of people who owe me money", "B how long is it", "A just you {b}", "C <laugh>"),
        new("A what would you do with a thousand gold", "B a bigger boat", "C <many> farms", "A pay my debts and be broke again"),
        new("A did anyone see where i parked my <mount1>", "B what color", "A brown", "C they are all brown", "A then i take any"),
        new("A i tried cooking <when>", "B in the game or for real", "A both went the same way", "C burned?", "A legendary burned"),
        new("A {b} you said <while> ago you would be right back", "B and here i am", "C a man of his word", "A its {day}"),
        new("A two truths and a lie. i own a boat, i like {zone}, i never died", "B the last one", "C the last one", "A that was fast"),
        new("A what is your lucky item", "B a <gear1>, never take it off", "C mine is a rock", "A does it work", "C still alive, so yes"),
        new("A what do we do if the <critter1>s unite", "B join them", "C they have already", "A we are not ready"),
        new("A i have <many> tabs open about <job1>", "B and what did you learn", "A that i have <many> tabs open", "C expert"),
        new("A petition for a chair at every quest giver", "B signed", "C signed twice", "A thats fraud {c}", "C my legs signed the second one"),
        new("A how do you all relax after a long day", "B <job>", "C fighting {mob}", "A so more work", "B different work"),
        new("A new challenge, a whole day without <drink1>", "B why would you do that", "C day over, i lost", "A it started a minute ago"),
        new("A my <relative1> says this game is for nerds", "B and", "A they asked for the download link", "C one of us"),
        new("A which one of you taught the {mob} to run in packs", "B it was peer pressure", "C {b} looks guilty", "B i want my lawyer"),
        new("A roses are red, my bags are full", "B the vendor is far", "C and my <mount1> is asleep", "A thats beautiful {c}")
    ];

    /// <summary>Shouted in a zone</summary>
    public static readonly IReadOnlyList<BotDialogue> Zone =
    [
        new("A is somebody else after the {mob} here", "B me", "A share?", "B sure, plenty of them"),
        new("A who pulled half of {zone} to the road", "B sorry", "C <laugh> i just ran through that", "B it was an accident", "A it is always an accident"),
        new("A road is clear for now, move your packs", "B on my way", "C clear until when", "A until its not"),
        new("A careful around here, i got jumped by a {mob}", "B just one?", "A it felt like more", "C they do that"),
        new("A how do i get up that hill", "B other side", "A i was on the other side", "B the other other side", "C glide from the top", "A of the hill i cant get up?"),
        new("A does {zone} have a workbench somewhere", "B in town, i think", "A which town", "B the one with the workbench"),
        new("A hi to whoever just rode past me", "B hi", "C that was me, hi", "A so many friends"),
        new("A saw somebody in red near the road, watch out", "B how many", "A one, and a fast one", "C staying in town then"),
        new("A thanks to whoever killed that thing behind me", "B np", "C you had <many> behind you", "A i know of one"),
        new("A is it worth staying in {zone} at {level}", "B a bit longer, yes", "C finish the quests first", "A ok <thanks>"),
        new("A who left a boat on the beach", "B its a landmark now", "C leave it, i use it to find my way"),
        new("A i can hear a {mob} but i cant see it", "B look up", "A oh", "A OH", "C and there he goes"),
        new("A lost my way, everything here looks the same", "B follow the road", "A which road", "C the one you are on, probably"),
        new("A quick, what is <direction> of here", "B more of this", "C trouble"),
        new("A anyone want to clear the {mob} together", "B im nearly done, sorry", "C same, two left", "A fine, the hard way then"),
        new("A who is singing", "B me", "C dont stop, its nice", "A i never said stop"),
        new("A there is a <critter1> staring at me", "B stare back", "A it did not blink", "B then you lost"),
        new("A nice farm by the road, whoever owns it", "B <thanks>, took me <while>", "A love the fence", "C the scarecrow is creepy though", "B thats the point"),
        new("A was there an earthquake or was that a wagon", "B wagon", "C my wagon, sorry", "A slow down {c}"),
        new("A is the shop here any good", "B they sell arrows and regret", "C and they buy <goods>", "A regret it is"),
        new("A can somebody look behind me", "B there is a {mob}", "A is it big", "B run"),
        new("A whoever plays the drum in {zone}, more please", "B thats a <critter1> in a barrel", "A then more <critter1>"),
        new("A i am stuck between two rocks", "B how", "A confidence", "C take a picture first, then we help"),
        new("A shortcut through the <critter1>s, who is with me", "B no", "C no", "A see you on the other side", "B he is not coming back"),
        new("A is this the line for the {mob}", "B yes, i am first", "C second", "A do we take numbers now"),
        new("A who dropped <many> <goods1> on the road", "B breadcrumbs, so i find my way back", "C i picked them up", "B oh no")
    ];

    /// <summary>Trade chat. The first voice has something in its bags.</summary>
    public static readonly IReadOnlyList<BotDialogue> Trade =
    [
        new("A wts {item}, {price}", "B {less}?", "A cant go that low", "B ok {price} then", "A sold, mail is on the way"),
        new("A wts {item} {price} or offer", "B offer {less}", "A fine, sold to {b}"),
        new("A selling {item}, {price}", "B is that per piece", "A <yes>", "C ill take it", "A sold, <thanks> {c}", "B too slow again"),
        new("A wts {item}", "B how much", "A {price}", "B sold", "A easy"),
        new("A anyone need {item}? {price}", "B saw it cheaper on ah", "A then buy it there", "C ill take yours", "A sold. see {b}?"),
        new("A wts {item}, last one, {price}", "B you said that <when>", "A this is the last last one", "B <laugh> ok ill take it", "A sold"),
        new("A pc on {item}?", "B around {price}", "C {less} on a bad day", "A and today?", "C bad day"),
        new("A what does {item} go for right now", "B {price} last i looked", "A <thanks>", "C look twice, it jumps around"),
        new("A wtb <goods1>", "B how many", "A a stack", "B got it, come to <place>", "A omw, <thanks>"),
        new("A wtb <goods1>, paying fair", "B fair for you or for me", "A yes", "C <laugh>", "B ok fine, sending a stack"),
        new("A wtb <many> stacks of <goods1>", "B what are you building", "A a mistake", "B i have some, ill mail it", "A legend"),
        new("A who sells <goods1> at that price and sleeps well", "B me", "C guilty too", "A i hope your farm gets rain. too much of it"),
        new("A <goods1> went up again", "B good", "A not good", "B depends on what you grow"),
        new("A wtt <goods1> for <goods2>", "B how many for how many", "A one to one", "B two to one and we talk", "A done"),
        new("A is anybody still buying <goods1>", "B crafters", "C for the next <while> anyway", "A ok listing it now"),
        new("A wts {item} {price}", "B thats a steal", "C literally, thats robbery", "A quality has its price", "B ok ok, taken", "A sold to somebody with taste"),
        new("A to whoever bought my {item}: thank you", "B you are welcome, i think it was me", "A enjoy"),
        new("A the listing fee is eating me alive", "B sell in chat then", "A i am. nobody answers", "C hi", "A oh. hi"),
        new("A wtb a <gear1>, nothing fancy", "B i can craft you one", "A how long", "B <while>", "A i can wait, <thanks>"),
        new("A price check on a used <gear1>", "B vendor it", "A rude", "C true though", "A fine, off to the vendor"),
        new("A stop undercutting the <goods1>, we all lose", "B no", "C also no", "A i tried"),
        new("A wts {item}, bundle deal", "B whats in the bundle", "A {item} and my respect", "B how much without the respect", "A {less}", "B sold"),
        new("A i pay {price} for a {item}", "B i have one, meet me at <place>", "A two minutes", "B its yours"),
        new("A whats selling well at the moment", "B <goods1>", "C dont tell everyone {b}", "B too late"),
        new("A wts {item}, slightly used", "B how slightly", "A i looked at it once", "B {less}", "A sold"),
        new("A how do i know if {price} is fair for {item}", "B if you feel bad its fair", "C ask twice, pay once", "A <thanks>, i feel bad"),
        new("A wtb <goods1>, no jokes this time please", "B i have a stack, no jokes", "A really", "B really, its in the mail", "C proud of you {b}"),
        new("A everything is <very> expensive today", "B its {day}", "A what does that have to do with it", "B nothing, but i sound smart")
    ];

    /// <summary>The channel for finding a group</summary>
    public static readonly IReadOnlyList<BotDialogue> GroupFind =
    [
        new("A lfm quests in {zone}, need one more", "B {class} here", "A inv sent", "C still room?", "A just filled up, sorry"),
        new("A lfg, {class} {level}", "B come with us, we are two", "A where", "B {zone}, i invite you", "A <thanks>"),
        new("A need a healer, we keep dying", "B how much is keep", "A <many> times", "B ok im coming, stop dying", "A no promises"),
        new("A lf one tank", "B i can tank a little", "A how little", "B two hits", "A good enough, inv"),
        new("A anyone else on the {mob} quest", "B yes, team up?", "A inv me", "B done"),
        new("A lfm, bring food", "B what for", "A for me", "B <laugh> ok inv"),
        new("A lfg anything, bored", "B we need a {class}", "A im a {class}", "B i know, i looked", "A inv"),
        new("A last spot, {zone} quests, go fast", "B me", "C me", "A {b} was first, sorry {c}", "C every time"),
        new("A looking for people who read quest text", "B good luck", "C i read some of it", "A hired"),
        new("A lf group, level {level}, i follow orders", "B what if i dont give any", "A then i stand still", "B fine, come along"),
        new("A who wants to go and hit a big thing", "B how big", "A very", "C im in", "B not without a healer", "C i bring bandages", "A that settles it"),
        new("A our healer went to bed", "B smart move", "A so we need a new one", "C what does it pay", "A gratitude", "C ok but only for an hour"),
        new("A group for {zone} is done, thanks all", "B was fun", "C same time tomorrow?", "A sure"),
        new("A lfm but only patient people", "B define patient", "A you just passed, inv"),
        new("A lfm, must laugh at my jokes", "B what level of funny", "A low", "B inv, i lower my standards"),
        new("A lfg {class} {level}, i brought <food>", "B you had me at <food>", "A inv", "B sent"),
        new("A one more for {zone} and we go", "B is it the kind of group that wipes", "A only twice", "C im in, i like those numbers", "A full, off we go")
    ];

    /// <summary>Party and raid chat while nothing happens</summary>
    public static readonly IReadOnlyList<BotDialogue> Party =
    [
        new("A how is everyone on supplies", "B good", "C out of <food>, otherwise fine"),
        new("A this group is <good>", "B dont jinx it", "A too late"),
        new("A one more after this?", "B sure", "C i said that <many> times <when>"),
        new("A wait, need to drink", "B k", "A ok go"),
        new("A who has the map", "B i thought you did", "A we are doomed"),
        new("A {b} you hit <very> hard", "B its the <gear1>", "A of course it is"),
        new("A brb, <drink1>", "B k", "A back", "B that was fast", "A it was already made"),
        new("A my bags are full again", "B throw out the <goods1>", "A never"),
        new("A are we lost", "B no", "B a little", "A thought so"),
        new("A what level is everyone", "B {level} soon", "A nice, almost there"),
        new("A i like this party, nobody yells", "B YET", "A <laugh>"),
        new("A dont stand behind me when i ride", "B why", "A you will see"),
        new("A who keeps jumping", "B me", "C me too", "A carry on"),
        new("A repair before the next one?", "B good idea", "C mine is nearly gone"),
        new("A i have to go in a bit", "B aw", "A one more. ok two more"),
        new("A {b} watch your feet next time", "B i was watching the big one", "A so was i, from the ground"),
        new("A anyone want <goods1>? got too much", "B send it", "A next time we trade"),
        new("A who is the leader here", "B you", "A oh no"),
        new("A if i fall, tell my <mount1> i love it", "B it knows", "C can i have it", "A no"),
        new("A left or right", "B left", "C right", "A straight then"),
        new("A drinking game, one sip per <critter1>", "B i would be asleep in <while>", "A <drink1> then")
    ];

    /// <summary>Guild chat</summary>
    public static readonly IReadOnlyList<BotDialogue> Guild =
    [
        new("A what is the plan for tonight", "B <job>", "C whatever {a} does", "A i asked so i dont have to decide"),
        new("A anyone need something crafted", "B a <gear1> would be nice", "A bring me the <goods1>", "B deal"),
        new("A {b} you still owe me <many> silver", "B i dont remember that", "C i do", "B thanks {c}"),
        new("A should we do something together on the weekend", "B yes please", "C sunday works", "A sunday then", "B who writes it down", "A nobody, as usual"),
        new("A who is the best cook in this guild", "B not me", "C not {b}", "B hey", "A i asked for the best, not the worst"),
        new("A {level} soon, then i can finally help you all", "B you help already", "C mostly with the jokes", "A its a role"),
        new("A i left some <goods1> for whoever needs it", "B you are the best", "C already gone?", "B maybe"),
        new("A how is everybodys farm", "B overgrown", "C somebody took my <goods1>", "A was it the <critter1>s", "C it was {b}"),
        new("A guild photo when", "B when everyone has pants", "A so never", "C i have pants", "A one of us then"),
        new("A i am proud of this little guild", "B aww", "C who are you and what did you do with {a}"),
        new("A does {guild} have a song", "B we should", "C please no", "B la la {guild}", "C i leave for real this time"),
        new("A my <relative1> joined the game", "B bring them in", "A they are better than me already", "C not hard {a}"),
        new("A when was the last time we all died together", "B <when>", "C good times", "A we should do that again"),
        new("A need a hand with a quest later", "B whisper me", "C im around too", "A this is why i stay here"),
        new("A who changed the plan", "B there was a plan?", "A there was", "C classic {guild}"),
        new("A motivational speech please", "B you can do it, probably", "C it cant get worse", "A i feel nothing. perfect"),
        new("A i call the last piece of <food1>", "B thats not how chat works", "C i ate it", "A traitor"),
        new("A quiet tonight", "B shh, im hiding from work", "C it is {day}", "B exactly")
    ];

    /// <summary>Family chat</summary>
    public static readonly IReadOnlyList<BotDialogue> Family =
    [
        new("A did you eat something", "B <food1>", "A thats not a meal", "B it was a big one"),
        new("A who left the farm gate open", "B not me", "A the <critter1>s are gone", "B ok it was me"),
        new("A how was your day", "B long", "A rest a bit, then come online", "B im already online", "A even better"),
        new("A dont forget the family quest", "B i wont", "A you did <when>", "B thats why you remind me"),
        new("A im proud of you", "B what did i break", "A nothing, i mean it", "B oh. <thanks>"),
        new("A dinner in half an hour", "B real dinner or game dinner", "A yes")
    ];

    /// <summary>Said out loud between bots that stand together</summary>
    public static readonly IReadOnlyList<BotDialogue> Local =
    [
        new("A is that your <mount1>", "B no, i thought it was yours", "A it looks at us like it is ours"),
        new("A you come here often", "B for the quests", "A me too. nice quests"),
        new("A psst", "B what", "A nothing, just checking"),
        new("A i like your <gear1>", "B <thanks>, found it", "A where", "B on somebody"),
        new("A after you", "B no, after you", "A i insist", "B ok we are going to be here all {hour}"),
        new("A have you talked to {npc} yet", "B <yes>, talks a lot", "A about what", "B {zone}, mostly"),
        new("A does {npc} ever go home", "B never seen it", "A respect"),
        new("A what a {hour}", "B quiet", "A dont say that"),
        new("A did you hear that", "B that was my stomach", "A ok good. i mean, not good"),
        new("A where are you headed", "B {zone}, and you", "A same, but slower"),
        new("A bet i can jump over that", "B over what", "A never mind, i cant"),
        new("A my feet hurt", "B we have <mount>s", "A my <mount1> has feet too"),
        new("A {b}, right?", "B who is asking", "A {a}. we met", "B did we", "A i remember your <gear1>"),
        new("A is there anything to drink around here", "B the sea", "A anything else"),
        new("A one of us should keep watch", "B you do it", "A ok", "A im bored"),
        new("A is it far to <place>", "B depends on the <mount1>", "A i have none", "B then its far"),
        new("A look at {npc}, always working", "B unlike us", "A we are on a break", "B since when", "A since <when>"),
        new("A hold my <gear1>", "B what are you going to do", "A nothing, my hands are full"),
        new("A is there something on my <gear1>", "B yes", "A what", "B stats. bad ones"),
        new("A do you think {npc} likes us", "B {npc} tolerates us", "A i take it"),
        new("A lets just sit here for a bit", "B in the middle of {zone}?", "A best seats in the house"),
        new("A how much would you pay for {npc}s job", "B what is the job", "A standing", "B i do that for free")
    ];

    /// <summary>Said by one bot about what is around it</summary>
    public static readonly IReadOnlyList<string> Surroundings =
    [
        "what a {hour}", "a fine {hour} in {zone}", "{zone} looks <good> in the {hour}", "{npc} again. hello", "i wonder what {npc} does all day", "does {npc} ever blink",
        "{npc} knows something", "hm, {npc} looks <feeling>", "should i talk to {npc}? i should", "the {hour} air is nice here", "too many hills in {zone}", "so this is {zone}",
        "last {hour} there were more people here", "i could build a farm right here", "nice spot, bad neighbors", "that {mob} is looking at me", "did that {mob} just wink",
        "smells like <critter> here", "something moved <direction>", "careful with those {mob}", "{npc} sells nothing i need and i want all of it",
        "one of these days i will ask {npc} for a raise", "good {hour} for <job>", "is that <critter> new", "i swear {npc} stood somewhere else <when>", "somebody should paint this",
        "{npc} gave me a look just now", "a {hour} like this is worth more than loot", "i think {npc} is following me with the eyes", "{zone} by {hour}, not bad",
        "if {npc} can stand all day so can i", "listen. nothing. i love this {hour}", "who waters all this", "wonder where that path goes. <direction>, i guess"
    ];

    /// <summary>Said in trade chat by a bot that just put something on the auction house</summary>
    public static readonly IReadOnlyList<string> Adverts =
    [
        "wts {item}, its on the auction house", "selling {item} on ah", "{item} up on the auction house, {price}", "put some {item} on the ah if anyone needs it",
        "wts {item}, {price} on ah", "{item} on ah, go go go", "who needs {item}? check the auction house", "fresh {item} on the ah", "{item} for {price}, look at the ah before {day} is over",
        "listed {item}. be nice to it", "{price} for {item} on ah, i think thats fair", "cleaned out my bags, {item} is on ah now", "someone take this {item} off my hands, its on ah", "{item} on ah. yes again"
    ];

    /// <summary>All tables, for the tests</summary>
    public static IEnumerable<IReadOnlyList<BotDialogue>> All => [Faction, Zone, Trade, GroupFind, Party, Guild, Family, Local];

    /// <summary>
    /// The conversations that belong in a channel, null when it has none
    /// </summary>
    public static IReadOnlyList<BotDialogue> For(ChatType type) => type switch
    {
        ChatType.Ally or ChatType.Region => Faction,
        ChatType.Shout => Zone,
        ChatType.Trade => Trade,
        ChatType.GroupFind => GroupFind,
        ChatType.Party or ChatType.Raid => Party,
        ChatType.Clan => Guild,
        ChatType.Family => Family,
        ChatType.White => Local,
        _ => null
    };
}
