namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// How somebody goes on in a conversation, whatever it is about
/// </summary>
public enum BotReaction
{
    /// <summary>Takes the side of {name}</summary>
    Agree,

    /// <summary>Thinks {name} is wrong</summary>
    Disagree,

    /// <summary>Asks on or keeps it going after {name} answered</summary>
    Follow,

    /// <summary>Has an answer to what {name} just said back</summary>
    Comeback
}

/// <summary>
/// What one kind of person says
/// </summary>
/// <param name="Openers">What it likes to talk about</param>
/// <param name="Greet">Said to a player it runs into</param>
/// <param name="Question">What it answers to a question it knows no answer to</param>
/// <param name="Mutter">Said to nobody in particular</param>
public record BotPersonaTalk(IReadOnlyList<BotChatThread> Openers, IReadOnlyDictionary<BotReaction, IReadOnlyList<string>> Reactions,
    IReadOnlyList<string> Greet, IReadOnlyList<string> Question, IReadOnlyList<string> Mutter);

/// <summary>
/// What each kind of person says that the others would not. See <see cref="BotPersona"/>.
/// </summary>
public static class BotPersonaLines
{
    /// <summary>How often a bot reacts in its own way and not the way everybody does, in percent</summary>
    private const int OwnWayPercent = 60;

    /// <summary>How anybody may react</summary>
    public static readonly IReadOnlyDictionary<BotReaction, IReadOnlyList<string>> Common = new Dictionary<BotReaction, IReadOnlyList<string>>
    {
        [BotReaction.Agree] =
        [
            "{name} gets it", "this", "what {name} said", "<yes>, same here", "cant argue with that", "true", "was about to type that", "<think> {name} is right",
            "+1", "finally someone says it", "yeah ok that is fair", "facts", "seconded"
        ],
        [BotReaction.Disagree] =
        [
            "<no>", "hard disagree {name}", "i dont see it", "really? not for me", "that was never true", "{name} please", "eh. depends", "<wow>, no",
            "i tried that, it was <bad>", "strong words {name}", "source?", "counterpoint: no", "im gonna stop you right there"
        ],
        [BotReaction.Follow] =
        [
            "wait really?", "how so", "ok but why", "since when", "and that works for you?", "you sure {name}?", "say more", "is that a joke", "hm. never thought of that",
            "and then what", "for real?", "thats what i was afraid of", "ok now im curious", "how long did that take you"
        ],
        [BotReaction.Comeback] =
        [
            "<yes>", "just my experience", "trust me", "worked for me", "try it and see", "i said what i said", "dont look at me like that", "ask anyone",
            "ok maybe not always", "i have been doing it for <while>", "you will see", "long story", "ok fine, half of it is true", "<laugh>, believe what you want"
        ]
    };

    /// <summary>Said a minute after everybody else stopped</summary>
    public static readonly IReadOnlyList<string> Late =
    [
        "wait what are we talking about", "sorry, was fighting. what did i miss", "just read all that. <wow>", "late but i agree with {name}", "scrolled up. scrolled back down",
        "back. {name} what", "only saw this now <laugh>", "@{name} same", "had to read that twice", "ok i leave for a minute and this happens", "im late to this but no",
        "my chat was on another tab, what", "anyway"
    ];

    /// <summary>Somebody asked and nobody answered</summary>
    public static readonly IReadOnlyList<string> NobodyAnswered =
    [
        "anyone?", "hello?", "ok nobody then", "is this thing on", "dead chat <laugh>", "guess i will find out myself", "nevermind, got it", "...", "tough crowd", "cool cool cool",
        "i will take that as a no", "nvm"
    ];

    public static readonly IReadOnlyDictionary<BotPersona, BotPersonaTalk> All = new Dictionary<BotPersona, BotPersonaTalk>
    {
        [BotPersona.Veteran] = new(
        [
            new("back in my day we walked to {zone}. uphill", "both ways i assume", "here we go again", "and you were grateful for it", "tell us about the old <gear> again", "ok grandpa"),
            new("nobody reads quest text anymore", "there is text?", "i read the first line", "it says kill <many> of them, what else is there", "i used to. then i got old"),
            new("this used to be a quiet corner of {zone}", "it was never quiet", "that was before the <critter>s", "everything used to be something", "progress"),
            new("the <critter>s hit harder than they used to", "or you got slower", "they have been training", "they really do", "repair your stuff"),
            new("i remember when <goods> cost next to nothing", "sure you do", "and when was that", "we all bought too much of it", "now you need a loan"),
            new("people run past me like its a race", "it is a race", "sorry about that", "you could move faster", "i wave when i pass you, at least"),
            new("i give this new <gear> two days before it falls apart", "one day", "mine lasted an hour", "you say that about every <gear>", "they dont make them like they used to"),
            new("another evening, another <many> repairs", "stop standing in things", "that is what gold is for", "same", "cheaper than therapy"),
            new("why does everyone want to be a hero. someone has to grow the potatoes", "thank you for your service", "potatoes do pay", "i can do both", "the hero of potatoes"),
            new("i have died on every hill in {zone}. literally", "favorite one?", "same, i have a map of it", "that takes dedication", "the one by the river is nice"),
            new("kids today and their gliders", "you own <many> gliders", "jealous", "walking builds character", "have you tried it"),
            new("we used to share one <gear1> between <many> people", "and you liked it", "who got it on weekends", "explains the smell", "those were the days, i guess"),
            new("every new face in {zone} asks me the same three questions", "where is the vendor", "what are the other two", "and you answer them?", "be nice, you were new once"),
            new("i keep my first <gear1> in the warehouse", "aww", "does it still have the hole", "sell it already", "mine is there too"),
            new("nobody taps the map twice anymore", "what does that do", "nothing, i tried", "i tap it when im nervous", "is this a riddle")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["{name} has been around, you can tell", "been saying that for years", "somebody with sense for once", "<yes>. nothing new there", "exactly. nobody listens"],
            [BotReaction.Disagree] = ["{name}, i have boots older than that opinion", "tried it, regretted it, next", "that worked once. a long time ago", "you will learn", "seen it fail <many> times"],
            [BotReaction.Follow] = ["and who told you that", "how long have you been playing {name}", "that so", "and it only took you <while>", "you know how that ends right"],
            [BotReaction.Comeback] = ["i was there, you were not", "suit yourself", "come back in a year and say that again", "im too old for this", "mark my words"]
        },
        ["hm. another one", "watch your step {name}", "evening {name}", "you look new", "mind the <critter>s", "still standing i see"],
        ["used to know that", "nobody has told you?", "find out the hard way, we all did", "read the quest text", "in my day we just tried it"],
        ["my knees", "they changed something here", "i liked the old {zone} better", "one more and im done. i said that an hour ago", "nobody maintains these roads", "everything takes longer now", "used to be able to do this with my eyes closed"]),

        [BotPersona.Newbie] = new(
        [
            new("is there a way to turn around faster", "take the turn earlier", "every mount feels like a wagon at first", "no and it haunts me", "practice"),
            new("sorry if this is a stupid question but what does the <gear> do", "it goes on you", "look at the numbers. bigger is better", "no stupid questions here", "makes you look good, mostly"),
            new("i just found out you can swim down", "do not forget to come back up", "there is stuff down there too", "wait until you see the bottom", "how did you find out"),
            new("is it normal to have <many> quests open", "that is a small number", "yes. never look at the list", "drop the grey ones", "i have more, dont worry"),
            new("i sold something i needed", "we have all been there", "what was it", "look at the vendor again, maybe you can buy it back", "rule one, never sell anything"),
            new("how do people have a <mount> already", "they did the quest", "you will get one, keep going", "the animal shop", "they skipped sleep"),
            new("what do you do with all the <goods>", "sell it or craft with it", "save some, trust me", "trade packs eat a lot of it", "fill the warehouse and forget it"),
            new("i went the wrong way and now im in {zone}", "everybody ends up there", "make the best of it", "wrong way to where", "there are worse places"),
            new("i did my first dungeon and i have no idea what happened", "that is the correct experience", "did you win", "it makes sense the third time", "just follow the healer"),
            new("is the big one with the name dangerous", "if it has a name, yes", "try it and tell us", "bring friends", "only once"),
            new("ok i have a <thing> now. what do i do with it", "show it off", "you will find out by accident", "put it on a hotkey", "congratulations on your <thing>"),
            new("why does everybody jump all the time", "it is a way of life", "nobody knows", "you will start soon", "good for the knees"),
            new("is there a wrong way to hold a <gear1>", "yes, yours", "if it hurts, turn it around", "never thought about it", "ask the vendor"),
            new("somebody gave me <goods1> and ran away. what do i do", "say thanks to the wind", "you have a friend now", "plant it, eat it or sell it", "that is how it starts"),
            new("how do you all type and fight at the same time", "we die a lot", "practice", "i dont, i am dead right now", "one hand each")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["oh same", "i thought it was only me", "ok good to know", "writing that down", "thats what somebody told me too"],
            [BotReaction.Disagree] = ["but the quest guy said something else", "wait i did it the other way, is that bad", "hm that did not work for me", "are you sure? i just died doing that", "really? then what have i been doing"],
            [BotReaction.Follow] = ["how do you do that", "where do i find that", "is that hard", "does that cost anything", "can i do that at level {level}", "wait there is a button for that?"],
            [BotReaction.Comeback] = ["ok i will try", "oh. OH", "thanks, i feel less dumb now", "sorry, im new", "how does everybody know these things"]
        },
        ["hi! im new", "hey {name}, do you know the way", "oh hi, you look strong", "hello {name}! is it always this busy", "hi {name}, nice <gear>"],
        ["i was going to ask the same", "no idea im new, sorry", "if you find out please tell me", "is that something i should know", "oh no, is there a test"],
        ["ok which button was it", "i think im lost", "is that thing friendly", "do i need that <gear>?", "oh that is what that does", "why am i on fire", "note to self, dont press that again"]),

        [BotPersona.Trader] = new(
        [
            new("prices for <goods1> are <bad> <when>", "sell it anyway, tomorrow it is worse", "then hold on to it", "who even buys <goods1>", "i blame the farms", "good time to buy then"),
            new("anyone else sitting on way too much <goods>", "my warehouse is full of it", "make packs", "list it in small stacks", "sell low, cry later", "define too much"),
            new("rule of trade: never craft what you can buy cheaper", "rule two, never tell others rule one", "and what about the fun", "smart", "i craft at a loss and im proud of it"),
            new("made more with <job> <when> than with a whole week of questing", "how much more", "share the secret", "sure you did", "that says more about your quests"),
            new("who keeps undercutting by one copper", "me", "guilty", "its called strategy", "undercut back", "a monster"),
            new("time is gold. im broke in both", "same", "felt that", "sell some time then", "buy low, sleep high"),
            new("is a second farm worth it", "pays for itself in a week or two", "yes if you water it", "more farm, more work", "ask me when mine pays off"),
            new("i did the math on trade packs", "and?", "nobody asked for math", "and it was bad news?", "show your work", "did you count the walking"),
            new("bought a <gear> for cheap, sold it for less", "business genius", "the market is a harsh teacher", "you paid for the lesson", "teach me your ways"),
            new("always repair before you travel. free advice", "free? from you?", "what is the catch", "learned that <when>", "add it to my tab"),
            new("one day i will buy {zone}", "all of it?", "i will rent it from you", "with what money", "please fix the roads first"),
            new("<goods1> today, gold tomorrow", "or more <goods1> tomorrow", "how much are you sitting on", "poetry", "i buy that. not literally"),
            new("somebody bought all the <goods1> in one go", "it wasnt me", "that is somebody with a plan", "or a big mistake", "quick, list yours"),
            new("i sold {item} and now i miss it", "buy it back for double", "they grow up so fast", "circle of trade", "it is in a better bag now"),
            new("a good day is when the bags are empty and the purse is not", "and a bad day", "mine is the other way round", "words to live by", "put that on a sign")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["{name} knows the market", "good price for good advice", "sold", "that checks out", "i would invest in that"],
            [BotReaction.Disagree] = ["there is no money in that", "bad deal {name}", "the numbers say no", "i would not pay a copper for that", "you are leaving gold on the table"],
            [BotReaction.Follow] = ["and what does that cost", "is there gold in it", "how much per hour", "who is buying", "what is my cut"],
            [BotReaction.Comeback] = ["check the auction house if you dont believe me", "i have the receipts", "business is business", "that advice was free, the next one is not", "supply and demand"]
        },
        ["hi {name}, buying or selling?", "hello, nice <gear>. what did you pay for it", "good day {name}, good prices", "hey {name}. need anything?"],
        ["for a small fee i would know", "check what it sells for, that tells you a lot", "ask me something about prices", "no idea but i can sell you a map"],
        ["buy low, sell high, sleep never", "that is worth at least a few silver", "where did all my gold go", "somebody would pay for this view", "one more stack and i go home", "counting <goods> again", "the vendor laughed at me"]),

        [BotPersona.Roleplayer] = new(
        [
            new("The wind over {zone} carries strange news tonight.", "that was me, sorry", "What does it say?", "Then we should keep a watch.", "it says bring a coat"),
            new("I swore an oath to rid {zone} of every last {mob}.", "good luck with that", "A noble cause.", "they come back you know", "I shall stand with you."),
            new("Has anyone seen a traveler in a grey cloak?", "half the faction", "He went toward the mountains.", "that was my alt", "What do you want of him?"),
            new("They say a ship went down off the coast last night.", "was it carrying anything good", "The sea takes what it wants.", "i think that was my ship", "May the crew find the shore."),
            new("I drink to absent friends.", "To absent friends.", "they are just offline", "cheers", "Raise one for me as well."),
            new("The old roads are not safe after dark.", "Nor before it.", "use the new ones then", "Then travel with company.", "I carry a lantern and a very large hammer."),
            new("My blade has a name. It is a long story.", "please tell it", "is it something silly", "All good blades do.", "mine is called ouch"),
            new("I met a merchant who swore he had never seen the sun.", "that is just a crafter", "Did you buy something?", "A strange tale.", "i know him, he lives at the workbench"),
            new("The crops whisper at night. I have heard them.", "thats the scarecrow", "And what do they want?", "water probably", "Do not answer them."),
            new("Honor to those who hold the line in {zone}.", "o7", "Honor to them.", "And a warm meal afterwards.", "i held it for <while>, then i had dinner"),
            new("I dreamt of {zone} covered in snow.", "I dreamt of soup.", "An omen, surely.", "was i in it", "Dreams do not lie, they exaggerate."),
            new("A raven sat on my window this morning and would not leave.", "it wants rent", "What news did it bring?", "Feed it. Always feed them.", "are you sure it was not a chicken"),
            new("The {mob} were men once, or so the tale goes.", "that makes it worse", "Then may they find peace.", "explains their manners", "Who tells such tales?"),
            new("I carry a letter I have never opened.", "open it", "Some letters should stay closed.", "is it a bill", "From whom, friend?")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["Well spoken, {name}.", "Wise words.", "So it is written.", "The elders say the same.", "I will drink to that."],
            [BotReaction.Disagree] = ["You are mistaken, friend.", "The old songs tell it otherwise.", "I would not say that so loudly, {name}.", "Such talk brings bad luck.", "By the goddess, no."],
            [BotReaction.Follow] = ["Tell me more, {name}.", "And how did it end?", "Who told you this?", "What brought you to that?", "Speak plainly, friend."],
            [BotReaction.Comeback] = ["I have seen it with my own eyes.", "On my honor.", "Doubt me if you must.", "The road teaches many things.", "Time will tell."]
        },
        ["Well met, {name}.", "Safe travels, {name}.", "Hail, {name}!", "The road is long, {name}. Rest a while.", "Greetings, traveler.", "May your blade stay sharp, {name}."],
        ["Only the goddess knows.", "Ask the old man at the inn.", "Some questions are better left alone.", "The answer lies on the road.", "I have wondered about that myself, friend."],
        ["A storm is coming.", "These stones are older than any kingdom.", "I should write this down in my journal.", "Something watches from the trees.", "Quiet. Too quiet.", "My grandmother told stories about this place.", "The stars look different in {zone}."]),

        [BotPersona.Joker] = new(
        [
            new("what do you call a <critter1> with a <gear>", "what", "overgeared", "better equipped than me", "a raid boss", "my replacement"),
            new("i asked a <critter1> for directions. he was <very> rude", "did you say please", "they are all like that", "what did he say", "skill issue"),
            new("i am starting a guild for people who hate guilds", "im in", "i refuse to join. perfect", "who is the leader", "first rule, nobody shows up"),
            new("my farm grew <many> potatoes and one regret", "plant fewer regrets", "how much for the regret", "same harvest here", "the potatoes will forgive you"),
            new("plot twist: the {mob} are the ones doing daily quests on us", "explains a lot", "do they get a chest", "that is why they never give up", "i need to sit down"),
            new("i told a joke to a <critter1>. it attacked me", "fair review", "what was the joke", "tough crowd in {zone}", "same thing happens to me in guild chat"),
            new("hot new trend: reading the map BEFORE getting lost", "sounds fake", "wont catch on", "i prefer the surprise", "who has time for that"),
            new("im not lost, im on a scenic route to <place>", "for <while>?", "send pictures", "the scenery is a wall", "classic"),
            new("rate my day: fell off a cliff, landed in a boat, boat was not mine", "10/10", "whose boat", "that is a good day", "that explains my boat"),
            new("if my <mount1> could talk it would ask for a raise", "mine would ask for a new owner", "what do you pay it", "mine would just scream", "hay raise"),
            new("why did the <critter1> cross the road", "to hit me in the back", "the road was in its path", "it pulled extra ones on the way", "why", "to undercut me by one copper"),
            new("i have a plan and it is a terrible one", "im listening", "those are the best ones", "does it involve <critter>s", "count me in", "last time we lost the boat"),
            new("i put a <gear1> on a <critter1> and now it outranks me", "salute it", "promote it", "does it take orders", "what is its build"),
            new("breaking news: local {mob} tired of being farmed", "more at eleven", "who gave them a union", "statement from the farmers?", "finally somebody said it"),
            new("i have a black belt in falling", "who is your teacher", "gravity. great guy", "show us", "from what height"),
            new("doctor said i need more iron so i mined some", "that is not how", "chew carefully", "what about the vitamins", "he meant ingots")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["{name} for president of {zone}", "putting that on a <gear>", "standing ovation", "i laughed, then i agreed", "the prophecy was true"],
            [BotReaction.Disagree] = ["sir this is a <critter> farm", "objection, that is hearsay", "my <pet> disagrees and so do i", "wrong, but said with confidence", "i asked a <critter>, it said no"],
            [BotReaction.Follow] = ["go on, im taking notes in crayon", "does it come in blue", "and did the <critter> survive", "is this going to be on the exam", "ok but have you considered <food>", "blink twice if you need help {name}"],
            [BotReaction.Comeback] = ["im here all week", "tip your vendor", "i dont make the rules. i ignore them", "my lawyer is a <critter>, he will be in touch", "well now you made it weird"]
        },
        ["{name}! you owe me <food>. dont ask why", "oh look, a person", "halt, {name}! ok carry on", "hey {name}, seen a <critter> with a <gear>?", "you didnt see me here {name}"],
        ["<many>. the answer is <many>", "yes, but only on a {day}", "ask your <mount>, mine knows", "i could tell you but then the <critter>s would know", "the real answer was the friends we made along the way"],
        ["da da da dum", "i am one with the <critter>", "somebody put a hill in my way again", "*heroic music*", "who parked this tree here", "10 points for style", "this is my good side", "beep. just kidding"]),

        [BotPersona.Fighter] = new(
        [
            new("anyone up for a duel near {zone}", "after this quest", "you beat me last time", "no thanks, my pride is still broken", "bring gold", "maybe later"),
            new("{class} is stronger than people think", "until you meet a real one", "thats what every {class} says", "agreed", "in the right hands", "prove it"),
            new("best feeling in the game is winning with a sliver of health", "worst one is losing to it", "i like winning with all of it", "adrenaline", "that is just healing late"),
            new("people keep running away from me", "have you tried smelling better", "good, less work", "you run too", "chase them then"),
            new("no gear makes up for bad timing", "it helps a lot though", "and no timing for bad gear", "spoken like someone with bad gear", "true, learned that <when>"),
            new("what do you open a fight with", "a prayer", "whatever is not on cooldown", "stun first, think later", "i run at them and yell"),
            new("i trained against <critter>s for <while>. im ready", "ready for more <critter>s", "they trained too", "and who won", "respect"),
            new("honor is nice but have you tried winning", "both", "one leads to the other", "ask me when i win one", "honor buys gear. so, winning"),
            new("somebody in {zone} thinks he can fight", "was it you", "go show him", "name?", "leave him alone, he is level {level}"),
            new("the trick is to hit them first and last", "and in between?", "genius", "write a book", "works on <critter>s at least"),
            new("i dont lose. i learn. i learned <many> things <when>", "<laugh>", "a great student", "must be very wise by now", "same teacher here"),
            new("whoever hit me from behind in {zone}, turn around next time", "that was the plan", "did you win", "he is still running", "honorable of you to ask"),
            new("<many> wins, one loss, and all you hear about is the loss", "tell us about the loss", "who was it", "i want to meet that person", "one that we know of"),
            new("what matters more, gear or hands", "hands", "gear, then hands", "friends", "whichever one i am missing"),
            new("sparring near {zone} later, no hard feelings after", "i have hard feelings before", "count me in", "who brings the bandages", "do we bet")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["{name} can fight, i respect that", "strong take", "that is how winners talk", "hits hard because its true", "<yes>, tested in battle"],
            [BotReaction.Disagree] = ["settle it in a duel then", "say that again near {zone}", "weak", "{name} talks big for that health bar", "that gets you killed"],
            [BotReaction.Follow] = ["and did you win", "how many against how many", "what were you wearing", "who hit first", "would you do it again"],
            [BotReaction.Comeback] = ["name the place", "ask the ones i beat", "one on one, any time", "talk is cheap", "i let my <gear> do the talking"]
        },
        ["{name}. you look like you can take a hit", "hey {name}, duel?", "nice <gear> {name}. can you use it", "sup {name}, killed anything good?"],
        ["hit it and find out", "dunno, i just fight things", "whatever it is, bring a healer", "ask the loser"],
        ["next", "too slow", "is that all", "warming up", "i need a real opponent", "one more round", "they never learn", "my <gear> wants more"]),

        [BotPersona.Helper] = new(
        [
            new("if anyone new is stuck near {zone}, just ask", "you are too kind", "i will take you up on that", "faction needs more of you", "how do i open doors"),
            new("reminder to drink some water and stretch", "thanks mom", "good call", "my back thanks you", "i had <drink>, does that count"),
            new("small tip, talk to everyone with a mark over their head", "some of us learned that late", "good tip", "even the scary ones?", "thats how you get <many> quests at once"),
            new("dont forget to pick up your quest rewards", "i forgot <many> of them", "bless you", "there are rewards?", "just checked, thanks"),
            new("whoever helped me with that {mob} <when>, thank you", "you are welcome", "was not me but i accept", "this is why i like this faction", "any time"),
            new("carry food and a few potions, always", "i eat them all in the first hour", "words to live by", "or a friend who does", "learned that the hard way"),
            new("nobody has to rush. its a game", "tell that to my guild", "needed to hear that", "speak for yourself", "that is a nice way to see it"),
            new("congratulations to everyone who leveled <when>", "thanks!", "gz all", "still waiting for mine", "that is sweet"),
            new("how is everybody doing tonight", "<feeling>", "good, you?", "a bit <feeling> but fine", "better now that work is over", "hungry"),
            new("got some spare time, does anyone need a hand", "can you do my laundry", "need a hand with everything", "all good here but thanks", "you are one of the good ones"),
            new("quests get easier when you read what they want", "revolutionary", "i will try that some day", "who told you", "true, sadly"),
            new("if you see somebody sitting alone, say hi", "hi", "i was just resting but thank you", "that is how i met my guild", "will do"),
            new("left <food> by the road in {zone} for whoever needs it", "i needed it", "you are too good for this world", "the <critter>s thank you", "road snacks, nice"),
            new("what is something good that happened to you <when>", "i found <many> silver in an old bag", "nobody killed me", "i slept", "this question"),
            new("slow is fine, just keep going", "needed that", "tell my <mount>", "ok coach", "slow i can do")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["good point {name}", "thats a nice way to put it", "well said", "<yes>, and thanks for sharing", "{name} is right, listen to that"],
            [BotReaction.Disagree] = ["hm, i would do it a bit differently", "careful with that, it went wrong for me", "i see what you mean but no", "maybe, but there is an easier way", "not quite {name}, but close"],
            [BotReaction.Follow] = ["do you need help with that", "are you ok {name}", "how did it go in the end", "want me to come over", "did that work out for you"],
            [BotReaction.Comeback] = ["glad to help", "take your time with it", "whisper me if it does not work", "you got this", "no worries at all", "happens to everyone"]
        },
        ["hey {name}! need any help?", "hi {name}, hope you have a good {day}", "hello {name} :)", "welcome to {zone}, {name}", "hey {name}, take care out there"],
        ["not sure, but i can help you look", "let me think. no, sorry", "good question, maybe the map helps", "i think someone in town knows", "sorry {name}, wish i knew"],
        ["everyone doing ok?", "what a nice spot", "i hope that <critter> has a family", "one good deed left for {day}", "somebody dropped something here", "i should send my <relative> a message", "lovely weather in {zone}"]),

        [BotPersona.Quiet] = new(
        [
            new("nice evening", "it is", "yep", "for some", "where"),
            new("{zone} is quiet", "not anymore", "just how i like it", "shh", "too quiet"),
            new("hm", "hm", "what", "deep", "agreed"),
            new("<job> is relaxing", "it is", "until something bites you", "true", "best part of the game"),
            new("rain would be nice", "no", "yes", "my crops agree", "bring a hat"),
            new("almost {level}", "gl", "close", "keep going", "gz in advance"),
            new("good music here", "there is music?", "it really is", "turning it on now", "the harbor one is better"),
            new("long day", "same", "very", "rest", "tomorrow is longer"),
            new("tea time", "enjoy", "what kind", "same", "pour me one"),
            new("lost my hat", "found?", "which one", "sad", "buy another"),
            new("birds are loud today", "those are {mob}", "let them", "better than people", "mhm"),
            new("back", "wb", "from where", "hi", "didnt notice, sorry")
        ],
        new Dictionary<BotReaction, IReadOnlyList<string>>
        {
            [BotReaction.Agree] = ["yep", "same", "mhm", "true", "^"],
            [BotReaction.Disagree] = ["no", "nah", "doubt", "dont think so", "hm. no"],
            [BotReaction.Follow] = ["why", "how", "oh?", "when", "and?"],
            [BotReaction.Comeback] = ["yes", "just is", "eh", "ok", "fine"]
        },
        ["hey", "o/", "hi {name}", "*nods*", "evening"],
        ["dunno", "no idea", "maybe", "hm", "sorry, no"],
        ["hm", "nice", "ok", "...", "almost", "quiet here", "good spot"])
    };

    /// <summary>
    /// The lines somebody reacts with this time, its own or those of everybody
    /// </summary>
    public static IReadOnlyList<string> Reactions(BotPersona? persona, BotReaction reaction, Random random)
    {
        return persona is { } own && random.Next(100) < OwnWayPercent ? All[own].Reactions[reaction] : Common[reaction];
    }
}
