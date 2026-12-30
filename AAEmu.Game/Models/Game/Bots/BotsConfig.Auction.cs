namespace AAEmu.Game.Models.Game.Bots
{
    public partial class BotsConfig
    {
        /// <summary>
        /// How many lots a bot puts up at most on one visit to the auction house
        /// </summary>
        public int AuctionLotsPerTurn { get; set; } = 3;

        /// <summary>
        /// How many lots a bot buys at most on one visit without needing them. What it needs comes on top.
        /// </summary>
        public int AuctionBuysPerTurn { get; set; } = 2;

        /// <summary>
        /// Bots leave an item alone once this many lots of it are up for sale, whoever put them there
        /// </summary>
        public int AuctionMaxLotsPerItem { get; set; } = 3;

        /// <summary>
        /// Bots fill up every kind of goods to this many lots, such as ore or lumber.
        /// Gear gets three times as many, food and potions twice as many and furniture four times as many.
        /// </summary>
        public int AuctionLotsPerKind { get; set; } = 4;

        /// <summary>
        /// A bot without anything to sell that is short at the auction house gathers or makes some of it, for the share of
        /// its value in <see cref="AuctionStockCostPercent"/>. Monsters of 3.5 drop hardly anything that can be sold.
        /// </summary>
        public bool AuctionStockGoods { get; set; } = true;

        /// <summary>
        /// What goods from <see cref="AuctionStockGoods"/> cost a bot, in percent of their value
        /// </summary>
        public int AuctionStockCostPercent { get; set; } = 50;

        /// <summary>
        /// Bots open the coinpurses, unidentified items they find when there is money or something to sell in them. They pay the labor for it.
        /// </summary>
        public bool OpenBoxes { get; set; } = true;
    }
}
