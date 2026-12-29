using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Merchant;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSBuyItemsPacket() : GamePacket(CSOffsets.CSBuyItemsPacket, 5)
{
    // The skill for buying reaches 4 m, and the displayed wagons and boats are large themselves
    private const float MaxObjectDistance = 6f;

    // Goods of the shop that opens from the guild window
    private const uint GuildShopPackId = 304;

    public override void Read(PacketStream stream)
    {
        var npcObjId = stream.ReadBc();
        var npc = Connection.ActiveChar.ParentWorld.GetNpc(npcObjId);

        var doodadObjId = stream.ReadBc();
        var doodad =Connection.ActiveChar.ParentWorld.GetDoodad(doodadObjId);

        var unkId = stream.ReadUInt32(); // type(id)?

        var nBuy = stream.ReadByte();
        var nBuyBack = stream.ReadByte();

        Logger.Debug($"NPCObjId:{npcObjId} DoodadObjId:{doodadObjId} unkId:{unkId} nBuy:{nBuy} nBuyBack{nBuyBack}");

        // If a NPC was provided, check if it's valid
        if (npcObjId != 0 && (npc == null || !npc.Template.Merchant))
            return;
        MerchantGoods pack = null;
        if (npc != null)
        {
            var dist = MathUtil.CalculateDistance(Connection.ActiveChar.Transform.World.Position, npc.Transform.World.Position);
            if (dist > 3f) // 3m should be enough for NPC shops
            {
                Connection.ActiveChar.SendErrorMessage(ErrorMessageType.TooFarAway);
                return;
            }
            pack = NpcManager.Instance.GetGoods(npc.TemplateId);
        }

        // If a Doodad was provided, check if we're near it
        if (doodadObjId != 0)
        {
            if (doodad == null)
                return;
            var dist = MathUtil.CalculateDistance(Connection.ActiveChar.Transform.World.Position, doodad.Transform.World.Position);
            if (dist > MaxObjectDistance)
            {
                Connection.ActiveChar.SendErrorMessage(ErrorMessageType.TooFarAway);
                return;
            }
        }

        var money = 0L;
        var honorPoints = 0L;
        var vocationBadges = 0L;

        // The 3.5 client has no packet of its own for goods that cost coins, such as the designs on Mirage Isle
        var coinOffers = new List<DoodadFuncPurchase>();
        if (npcObjId == 0 && doodad != null)
        {
            Logger.Info($"{Connection.ActiveChar.Name} buys at object {doodad.TemplateId} with shop type {unkId}, {nBuy} items");
            if (nBuy == 0 && nBuyBack == 0 && CoinOffer(FunctionsOf(doodad), 0) is { } onlyOffer)
                coinOffers.Add(onlyOffer);
        }

        // The shop of the guild window has neither a merchant nor an object
        var isGuildShop = npcObjId == 0 && doodadObjId == 0;

        // Get list of items to buy from the shop
        var itemsBuy = new List<(uint itemId, byte itemGrade, int itemCount)>();
        for (var i = 0; i < nBuy; i++)
        {
            var itemId = stream.ReadUInt32();
            var grade = stream.ReadByte();
            var count = stream.ReadInt32();
            var currency = (ShopCurrencyType)stream.ReadByte();

            if (isGuildShop)
            {
                BuyInGuildShop(Connection.ActiveChar, itemId, count, currency, unkId);
                continue;
            }

            // If using a NPC shop, check if the NPC is selling the specified item
            if (npcObjId != 0 && (pack == null || !pack.SellsItem(itemId)))
                continue;

            // Without a NPC the object has to sell it (mirage furniture for example)
            // unkId value looks related to the "shop type" for buying, but unsure how it's all linked
            if (npcObjId == 0 && (doodad == null || !Sells(FunctionsOf(doodad), itemId, NpcManager.Instance.PackSells)))
            {
                if (doodad != null && CoinOffer(FunctionsOf(doodad), itemId) is { } offer)
                {
                    coinOffers.Add(offer);
                    continue;
                }

                Logger.Warn($"{Connection.ActiveChar.Name} asked for item {itemId} at object {doodad?.TemplateId ?? 0} with shop type {unkId}, which does not sell it");
                continue;
            }

            if (count <= 0 || PriceOf(ItemManager.Instance.GetTemplate(itemId), currency) is not { } price)
            {
                Logger.Warn($"{Connection.ActiveChar.Name} asked for {count} of item {itemId} with currency {currency}, which it is not sold for");
                continue;
            }

            itemsBuy.Add((itemId, grade, count));
            if (currency == ShopCurrencyType.Money)
                money += (long)price * count;
            else if (currency == ShopCurrencyType.Honor)
                honorPoints += (long)price * count;
            else
                vocationBadges += (long)price * count;
        }

        // Get a list of items to buy from the buyback window
        var itemsBuyBack = new Dictionary<Item, int>();
        for (var i = 0; i < nBuyBack; i++)
        {
            var index = stream.ReadInt32();
            var item = Connection.ActiveChar.BuyBackItems.GetItemBySlot(index);
            /*
            if (index >= Connection.ActiveChar.BuyBack.Length)
                continue;

            var item = Connection.ActiveChar.BuyBack[index];
            */
            if (item == null)
                continue;
            itemsBuyBack.Add(item, index);
            money += (int)(item.Template.Refund * ItemManager.Instance.GetGradeTemplate(item.Grade).RefundMultiplier / 100f) *
                     item.Count;
        }

        var useAAPoint = stream.ReadBoolean();

        if (money > Math.Min(Connection.ActiveChar.Money, int.MaxValue))
        {
            Connection.ActiveChar.SendErrorMessage(ErrorMessageType.NotEnoughMoney);
            return;
        }

        if (honorPoints > Connection.ActiveChar.HonorPoint)
        {
            Connection.ActiveChar.SendErrorMessage(ErrorMessageType.NotEnoughHonorPoint);
            return;
        }

        if (vocationBadges > Connection.ActiveChar.VocationPoint)
        {
            Connection.ActiveChar.SendErrorMessage(ErrorMessageType.NotEnoughLivingPoint);
            return;
        }

        foreach (var offer in coinOffers)
            offer.Use(Connection.ActiveChar, doodad, 0);

        var tasks = new List<ItemTask>();
        foreach (var (itemId, grade, count) in itemsBuy)
        {
            // Omit grade when creating to prevent "cheating" when creating the grade
            // Gear is handed out in the grade this merchant sells it in
            var soldGrade = pack?.Items.Find(item => item.ItemId == itemId)?.Grade ?? 0;
            var isGear = soldGrade > 0 && ItemManager.Instance.GetTemplate(itemId) is EquipItemTemplate;
            Connection.ActiveChar.Inventory.Bag.AcquireDefaultItem(ItemTaskType.StoreBuy, itemId, count, isGear ? soldGrade : -1);
            // Connection.ActiveChar.Inventory.Bag.AcquireDefaultItem(ItemTaskType.StoreBuy, itemId, count, grade);
        }

        foreach (var (item, index) in itemsBuyBack)
        {
            Connection.ActiveChar.Inventory.Bag.AddOrMoveExistingItem(ItemTaskType.StoreBuy, item);
            tasks.Add(new ItemBuyback(item));
            /*
            var res = Connection.ActiveChar.Inventory.AddItem(ItemTaskType.StoreBuy, item);
            if (res == null)
            {
                ItemManager.Instance.ReleaseId(item.Id);
                return;
            }

            if (res.Id != item.Id)
                tasks.Add(new ItemCountUpdate(res, item.Count));
            else
                tasks.Add(new ItemBuyback(item));
            Connection.ActiveChar.BuyBack[index] = null;
            */
        }

        if (honorPoints > 0)
        {
            Connection.ActiveChar.ChangeGamePoints(GamePointKind.Honor, -(int)honorPoints);
        }

        if (vocationBadges > 0)
        {
            Connection.ActiveChar.ChangeGamePoints(GamePointKind.Vocation, -(int)vocationBadges);
        }

        if (money > 0)
        {
            Connection.ActiveChar.ChangeMoney(SlotType.Inventory, -(int)money);
        }

        Connection.SendPacket(new SCItemTaskSuccessPacket(ItemTaskType.StoreBuy, tasks, []));
    }

    private static void BuyInGuildShop(Character character, uint itemId, int count, ShopCurrencyType currency, uint shopType)
    {
        var guild = character.Expedition;
        var template = ItemManager.Instance.GetTemplate(itemId);
        if (guild == null || !NpcManager.Instance.PackSells(GuildShopPackId, itemId)
            || GuildShopPrice(template, count, guild.Progress.Level) is not { } price)
        {
            Logger.Warn($"{character.Name} asked for {count} of item {itemId} with currency {currency} and shop type {shopType}, which the guild shop does not sell to this character");
            return;
        }

        if (character.Inventory.Bag.SpaceLeftForItem(itemId) < count)
        {
            character.SendErrorMessage(ErrorMessageType.BagFull);
            return;
        }

        var member = guild.SpendContributionPoint(character.Id, price);
        if (member == null)
        {
            Logger.Info($"{character.Name} has too few contribution points for {count} of item {itemId}, the price is {price}");
            return;
        }

        character.SendGamePointChange(GamePointKind.Contribution, -price);
        guild.SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
        character.Inventory.Bag.AcquireDefaultItem(ItemTaskType.StoreBuy, itemId, count);
    }

    /// <summary>
    /// What an order in the guild shop costs in contribution points
    /// </summary>
    /// <returns>Null when the order is not possible</returns>
    internal static int? GuildShopPrice(ItemTemplate template, int count, uint guildLevel)
    {
        if (template is not { ContributionPointPrice: > 0 } || count <= 0 || template.ExpeditionLevel > guildLevel)
            return null;

        var price = (long)template.ContributionPointPrice * count;
        return price <= int.MaxValue ? (int)price : null;
    }

    /// <summary>
    /// Everything an object can do in any of its phases
    /// </summary>
    private static IEnumerable<DoodadFuncTemplate> FunctionsOf(Doodad doodad)
    {
        return doodad.Template.FuncGroups
            .SelectMany(group => DoodadManager.Instance.GetFuncsForGroup(group.Id))
            .Select(func => DoodadManager.Instance.GetFuncTemplate(func.FuncId, func.FuncType));
    }

    /// <summary>
    /// Whether an object with these functions sells the item in its shop
    /// </summary>
    /// <param name="functions"></param>
    /// <param name="itemId"></param>
    /// <param name="isInPack">Looks an item up in a list of goods</param>
    /// <returns>False as well for an item that costs coins, which the object hands out itself</returns>
    internal static bool Sells(IEnumerable<DoodadFuncTemplate> functions, uint itemId, Func<uint, uint, bool> isInPack)
    {
        return functions.Any(function => function switch
        {
            DoodadFuncPurchase purchase => purchase.CoinItemId == 0 && purchase.ItemId == itemId,
            DoodadFuncStoreUi store => isInPack(store.MerchantPackId, itemId),
            _ => false
        });
    }

    /// <summary>
    /// The offer of an object that is paid with coins such as Gilda Stars
    /// </summary>
    /// <param name="functions"></param>
    /// <param name="itemId">0 for the only offer the object has</param>
    /// <returns>Null when there is none, or several and no item was named</returns>
    internal static DoodadFuncPurchase CoinOffer(IEnumerable<DoodadFuncTemplate> functions, uint itemId)
    {
        var offers = functions.OfType<DoodadFuncPurchase>()
            .Where(purchase => purchase.CoinItemId != 0 && purchase.CoinCount > 0 && (itemId == 0 || purchase.ItemId == itemId))
            .ToList();
        return itemId != 0 || offers.Count == 1 ? offers.FirstOrDefault() : null;
    }

    /// <summary>
    /// What one piece costs in the currency the client wants to pay with
    /// </summary>
    /// <returns>Null when the item is not sold for that currency</returns>
    internal static int? PriceOf(ItemTemplate template, ShopCurrencyType currency)
    {
        if (template == null)
            return null;

        return currency switch
        {
            ShopCurrencyType.Money when template.Price > 0 || (template.HonorPrice <= 0 && template.LivingPointPrice <= 0) => Math.Max(0, template.Price),
            ShopCurrencyType.Honor when template.HonorPrice > 0 => template.HonorPrice,
            ShopCurrencyType.VocationBadges when template.LivingPointPrice > 0 => template.LivingPointPrice,
            _ => null
        };
    }
}
