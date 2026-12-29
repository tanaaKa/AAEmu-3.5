using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Auction;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The part of <see cref="BotTrader"/> that decides what a bot puts up for sale, so that players find more than one kind
/// of goods, see <see cref="BotMarketRules"/>
/// </summary>
public partial class BotTrader
{
    /// <summary>A bot puts no more than this share of its money into goods it wants to sell</summary>
    private const int StockMoneyShare = 3;

    /// <summary>The asking price follows the market only up to this many times the worth</summary>
    private const int MaxMarketMarkup = 3;

    private static int s_stocked;

    /// <summary>What the bot bought on a whim. It is for its own use and does not go back to the auction house.</summary>
    private readonly HashSet<uint> _forOwnUse = [];

    /// <summary>
    /// Whether an item should wait for the auction house while the bag has other things to get rid of
    /// </summary>
    public bool IsMeantForAuction(Item item)
    {
        return Config.Auction && item?.Template != null && !_forOwnUse.Contains(item.TemplateId)
               && CanSell(item.Template, item.HasFlag(ItemFlag.SoulBound), false)
               && BotMarket.Worth(item.Template) * item.Count >= BotMarketRules.MinLotWorth
               && BotMarket.Offers().OfItem(item.TemplateId) < Config.AuctionMaxLotsPerItem;
    }

    /// <summary>
    /// Puts up a few lots of what the auction house is short of
    /// </summary>
    private bool Sell(Character character)
    {
        // Goods are paid for before they go up, so a bot that may not post must not get that far
        if (AccountManager.Instance.GetAuctionPostingAccess(character.AccountId) is not { CanPost: true })
            return false;

        var offers = BotMarket.Count();
        var own = AuctionManager.Instance.AuctionLots.Values.Where(lot => lot.ClientId == character.Id && lot.Item != null).Select(lot => lot.Item.TemplateId).ToList();
        var room = Math.Min(Config.AuctionLotsPerTurn, Math.Min(Config.AuctionMaxLotsPerBot - own.Count, Config.AuctionMaxBotLots - offers.BotLots));
        if (room <= 0)
            return false;

        var random = Random.Shared;
        var crafter = bot.Brain.Crafter;
        var questItems = BotOutfitter.QuestItems(character);
        var goods = character.Inventory.Bag.Items
            .Where(item => item?.Template != null && !own.Contains(item.TemplateId) && offers.OfItem(item.TemplateId) < Config.AuctionMaxLotsPerItem
                           && BotMarket.Worth(item.Template) * item.Count >= BotMarketRules.MinLotWorth
                           && MaySell(character, item, questItems.Contains(item.TemplateId)))
            .ToList();

        var listed = 0;
        while (listed < room && goods.Count > 0)
        {
            var index = BotMarketRules.PickMostNeeded(goods.ConvertAll(item => (BotMarket.KindOf(item.Template), crafter.ForSale.Contains(item.TemplateId))),
                offers.OfKind, Config.AuctionLotsPerKind, random);
            var chosen = goods[index];
            goods.RemoveAll(item => item.TemplateId == chosen.TemplateId);

            var worth = BotMarket.Worth(chosen.Template);
            if (crafter.ForSale.Contains(chosen.TemplateId) && offers.Prices.TryGetValue(chosen.TemplateId, out var marketPrice))
                worth = Math.Max(worth, Math.Min(marketPrice, worth * MaxMarketMarkup));
            if (!PutUp(character, chosen, BotMarketRules.LotSize(chosen.Count, worth, BotMarketRules.MaxLotWorth, random), worth, offers))
                continue;

            own.Add(chosen.TemplateId);
            listed++;
        }

        while (Config.AuctionStockGoods && listed < room && Stock(character, offers, own))
            listed++;

        return listed > 0;
    }

    /// <summary>
    /// Whether the bot has no better use for an item than to sell it
    /// </summary>
    private bool MaySell(Character character, Item item, bool questItem)
    {
        var template = item.Template;
        if (!CanSell(template, item.HasFlag(ItemFlag.SoulBound), questItem) || _forOwnUse.Contains(item.TemplateId))
            return false;

        // What is kept for a recipe stays in the bag, and what the bot made to sell always goes
        var crafter = bot.Brain.Crafter;
        if (crafter.Reserved.Contains(item.TemplateId))
            return false;
        if (crafter.ForSale.Contains(item.TemplateId))
            return true;
        if (BotPointShopper.IsKept(template) || BotOutfitter.WantsGear(character, template, item.Grade))
            return false;

        return !BotConsumables.IsConsumable(template) || template.LevelRequirement > character.Level
            || character.Inventory.GetItemsCount(SlotType.Inventory, item.TemplateId) > Config.ConsumableStock;
    }

    /// <summary>
    /// Has the bot gather or make goods that are missing at the auction house, pays their cost and puts them up
    /// </summary>
    /// <param name="own">What the bot has on offer, gets the new goods added</param>
    private bool Stock(Character character, BotOffers offers, List<uint> own)
    {
        if (character.Inventory.Bag.FreeSlotCount < 2)
            return false;

        var random = Random.Shared;
        var budget = Math.Max(0, character.Money) / StockMoneyShare;
        long CostOf(long worth, int count) => Math.Max(1, worth * count * Math.Max(0, Config.AuctionStockCostPercent) / 100);
        var missing = BotMarket.Goods
            .Where(good => good.Level <= character.Level && CostOf(good.Worth, 1) <= budget && offers.OfItem(good.ItemId) < Config.AuctionMaxLotsPerItem
                           && offers.OfKind(good.Kind) < BotMarketRules.TargetLots(good.Kind, Config.AuctionLotsPerKind) && !own.Contains(good.ItemId))
            .GroupBy(good => good.Kind).ToList();
        var index = BotMarketRules.PickMostNeeded(missing.ConvertAll(kind => (kind.Key, false)), offers.OfKind, Config.AuctionLotsPerKind, random);
        if (index < 0)
            return false;

        // Something that nobody offers yet comes first
        var pick = missing[index].OrderBy(good => offers.OfItem(good.ItemId)).ThenBy(_ => random.Next()).First();
        var affordable = budget * 100 / Math.Max(1, Config.AuctionStockCostPercent);
        var count = BotMarketRules.IsGear(pick.Kind) ? 1 : BotMarketRules.LotSize(Math.Min(pick.MaxStack, 100), pick.Worth, Math.Min(BotMarketRules.MaxLotWorth, affordable), random);
        var cost = CostOf(pick.Worth, count);
        if (cost > budget || !character.Inventory.Bag.AcquireDefaultItem(ItemTaskType.StoreBuy, pick.ItemId, count))
            return false;

        character.SubtractMoney(SlotType.Inventory, (int)cost, ItemTaskType.StoreBuy);
        own.Add(pick.ItemId);
        var item = character.Inventory.Bag.Items.Where(entry => entry?.TemplateId == pick.ItemId && !entry.HasFlag(ItemFlag.SoulBound)).MaxBy(entry => entry.Count);
        if (item == null || !PutUp(character, item, Math.Min(count, item.Count), pick.Worth, offers))
            return false;

        Interlocked.Increment(ref s_stocked);
        return true;
    }

    /// <summary>
    /// Puts a number of pieces of a stack on the auction house
    /// </summary>
    /// <param name="offers">What is on offer, gets the new lot added</param>
    /// <returns>False when the bot keeps the item</returns>
    private bool PutUp(Character character, Item item, int count, long worth, BotOffers offers)
    {
        var random = Random.Shared;
        var bag = character.Inventory.Bag;
        if (count < 1)
            return false;

        if (count < item.Count)
        {
            var slot = bag.GetUnusedSlot(-1);
            if (slot < 0)
                count = item.Count;
            else if (character.Inventory.SplitOrMoveItem(ItemTaskType.SwapItems, item.Id, SlotType.Inventory, (byte)item.Slot, 0, SlotType.Inventory, (byte)slot, count)
                     && bag.GetItemBySlot(slot) is { } part && part.TemplateId == item.TemplateId)
                item = part;
            else
                return false;
        }

        var template = item.Template;
        var (start, buyout) = AskingPrice(worth, item.Count, random);
        var duration = (AuctionDuration)random.Next(0, 4);

        // The listing fee is a percentage of the buyout, a bot that cannot pay it keeps the item
        var fee = buyout * 0.01 * ((int)duration + 1);
        if (character.Money < fee + 1)
            return false;

        var itemId = item.Id;
        var pieces = item.Count;
        // Field order of CSAuctionPostPacket
        bot.Send<CSAuctionPostPacket>(stream =>
        {
            stream.WriteBc(0); // auctioneer
            stream.WriteBc(0);
            stream.Write(itemId);
            stream.Write(start);
            stream.Write(buyout);
            stream.Write((byte)duration);
        });

        if (!AuctionManager.Instance.AuctionLots.Values.Any(lot => lot.Item?.Id == itemId))
            return false;

        Interlocked.Increment(ref s_listed);
        offers.Add(template.Id, BotMarket.KindOf(template), true, Math.Max(1L, buyout / Math.Max(1, pieces)));
        var name = LocalizationManager.Instance.Get("items", "name", template.Id, template.Name);
        Logger.Info($"Bot {bot.Name} put {pieces} x {name} ({template.Id}) on the auction house, buyout {buyout}, start {start}");
        bot.Social.Chatter.Advertise(character, name, buyout);
        return true;
    }
}
