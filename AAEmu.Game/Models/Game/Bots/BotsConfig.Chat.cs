namespace AAEmu.Game.Models.Game.Bots
{
    public partial class BotsConfig
    {
        /// <summary>
        /// Every bot is a certain kind of person, such as a grumpy veteran, a newbie or a trader, which decides what it
        /// talks about and how it answers
        /// </summary>
        public bool ChatPersonalities { get; set; } = true;

        /// <summary>
        /// Chance in percent that a conversation is one that is written out from start to end, where bots go back and
        /// forth. The rest is put together from an opening line and matching answers.
        /// </summary>
        public int ChatDialoguePercent { get; set; } = 40;

        /// <summary>
        /// Chance in percent that a conversation is about something the bot went through in the last 40 minutes, such as a
        /// death, a sold trade pack or a fight with a player. Needs a bot with something to tell.
        /// </summary>
        public int ChatStoryPercent { get; set; } = 30;

        /// <summary>
        /// About how many seconds pass between two conversations in trade chat, all bots together. With 0 there are none.
        /// </summary>
        public int ChatTradeIntervalSeconds { get; set; } = 240;

        /// <summary>
        /// About how many seconds pass between two conversations in the channel for finding a group. With 0 there are none.
        /// </summary>
        public int ChatGroupFindIntervalSeconds { get; set; } = 420;

        /// <summary>
        /// How much bots say in party and raid chat about the fight, low mana or a fallen friend. 100 is normal, 0 keeps
        /// them quiet. Only in groups with a player.
        /// </summary>
        public int ChatPartyPercent { get; set; } = 100;

        /// <summary>
        /// About how many seconds pass between two bits of talk in party and raid chat while nobody fights. With 0 there is none.
        /// </summary>
        public int ChatPartyIntervalSeconds { get; set; } = 300;

        /// <summary>
        /// Bots in a party or raid with a player only speak about what the group does and how, in every channel. When false they
        /// go on with their small talk there.
        /// </summary>
        public bool ChatPartyFocus { get; set; } = true;

        /// <summary>
        /// Some bots make typing mistakes, shorten words or send a sentence in two messages
        /// </summary>
        public bool ChatTypingHabits { get; set; } = true;

        /// <summary>
        /// Bots talk more in the evening and less at night and in the morning, by the clock of the server
        /// </summary>
        public bool ChatDailyRhythm { get; set; } = true;

        /// <summary>
        /// Bots remember players they grouped, traded or fought with, greet them accordingly and notice when they come back
        /// or gain a level. Forgotten when the server stops.
        /// </summary>
        public bool ChatRememberPlayers { get; set; } = true;

        /// <summary>
        /// Guilds whose members are legends to the bots, with commas between the names. Capitals do not matter.
        /// </summary>
        public string ChatLegendGuilds { get; set; } = "Coalition";

        /// <summary>
        /// Whether players with the [GM] tag in chat are legends to the bots as well
        /// </summary>
        public bool ChatLegendGameMasters { get; set; } = true;

        /// <summary>
        /// About how many seconds pass between two reactions of nearby bots to the same legend, all bots together. With 0
        /// nobody is a legend.
        /// </summary>
        public int ChatLegendIntervalSeconds { get; set; } = 180;

        /// <summary>
        /// Chance in percent that a conversation in faction chat is about another bot or a guild. With 0 nobody gossips.
        /// </summary>
        public int ChatGossipPercent { get; set; } = 35;

        /// <summary>
        /// How many of the opinions bots have of each other and of guilds are bad ones, in percent. Nothing bad is ever said
        /// about players and guilds with players.
        /// </summary>
        public int ChatGossipNegativePercent { get; set; } = 45;

        /// <summary>
        /// About how many seconds pass in a zone until the next bot asks in trade chat for something it wants to buy. With 0
        /// they do not ask.
        /// </summary>
        public int ChatWantedIntervalSeconds { get; set; } = 150;

        /// <summary>
        /// About how many seconds pass in a zone until the next bot without company looks for a group. With 0 they do not ask.
        /// </summary>
        public int ChatLookForGroupIntervalSeconds { get; set; } = 240;

        /// <summary>
        /// How many seconds at least lie between two bots that write about their own business in the trade channel or the
        /// one for groups of the same zone
        /// </summary>
        public int ChatBusinessGapSeconds { get; set; } = 25;
    }
}
