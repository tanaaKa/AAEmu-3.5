using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

/// <summary>
/// Tests for CSBuyItemsPacket class
/// </summary>
public class CSBuyItemsPacketTests
{
    [Test]
    public async Task Constructor_InitializesPacket()
    {
        // Arrange & Act
        var packet = new CSBuyItemsPacket();

        // Assert
        await Assert.That(packet).IsNotNull();
    }

    [Test]
    public async Task PriceOf_ItemForMoney_CannotBeHadForAnythingElse()
    {
        var item = new ItemTemplate { Price = 120 };

        await Assert.That(CSBuyItemsPacket.PriceOf(item, ShopCurrencyType.Money)).IsEqualTo(120);
        await Assert.That(CSBuyItemsPacket.PriceOf(item, ShopCurrencyType.Honor)).IsNull();
        await Assert.That(CSBuyItemsPacket.PriceOf(item, ShopCurrencyType.VocationBadges)).IsNull();
        await Assert.That(CSBuyItemsPacket.PriceOf(item, (ShopCurrencyType)99)).IsNull();
        await Assert.That(CSBuyItemsPacket.PriceOf(null, ShopCurrencyType.Money)).IsNull();
    }

    [Test]
    public async Task PriceOf_ItemForHonorOnly_IsNotFreeForMoney()
    {
        var item = new ItemTemplate { HonorPrice = 40 };

        await Assert.That(CSBuyItemsPacket.PriceOf(item, ShopCurrencyType.Honor)).IsEqualTo(40);
        await Assert.That(CSBuyItemsPacket.PriceOf(item, ShopCurrencyType.Money)).IsNull();
    }

    [Test]
    public async Task PriceOf_ItemWithoutAnyPrice_IsAGift()
    {
        await Assert.That(CSBuyItemsPacket.PriceOf(new ItemTemplate(), ShopCurrencyType.Money)).IsEqualTo(0);
    }

    [Test]
    [Arguments(30, 0, 1, 1u, 30)]
    [Arguments(30, 0, 3, 1u, 90)]
    [Arguments(150, 3, 1, 3u, 150)]
    [Arguments(150, 3, 1, 2u, null)]
    [Arguments(0, 0, 1, 8u, null)]
    [Arguments(30, 0, 0, 1u, null)]
    [Arguments(30, 0, -1, 1u, null)]
    [Arguments(3000, 0, int.MaxValue, 8u, null)]
    public async Task GuildShopPrice_ChargesPointsAndChecksTheGuildLevel(int points, int neededLevel, int count, uint guildLevel, int? expected)
    {
        var item = new ItemTemplate { Price = 100, ContributionPointPrice = points, ExpeditionLevel = neededLevel };

        await Assert.That(CSBuyItemsPacket.GuildShopPrice(item, count, guildLevel)).IsEqualTo(expected);
    }

    [Test]
    public async Task Sells_ObjectWithAShop_OnlySellsItsOwnGoods()
    {
        DoodadFuncTemplate[] chair = [null, new DoodadFuncUse(), new DoodadFuncPurchase { ItemId = 8591 }];
        DoodadFuncTemplate[] stall = [new DoodadFuncStoreUi { MerchantPackId = 7 }];

        await Assert.That(CSBuyItemsPacket.Sells(chair, 8591, IsInPack)).IsTrue();
        await Assert.That(CSBuyItemsPacket.Sells(chair, 6000, IsInPack)).IsFalse();
        await Assert.That(CSBuyItemsPacket.Sells(stall, 6000, IsInPack)).IsTrue();
        await Assert.That(CSBuyItemsPacket.Sells(stall, 8591, IsInPack)).IsFalse();

        static bool IsInPack(uint packId, uint itemId) => packId == 7 && itemId == 6000;
    }

    [Test]
    public async Task Sells_ItemThatCostsCoins_IsNotSoldForMoney()
    {
        DoodadFuncTemplate[] functions = [new DoodadFuncPurchase { ItemId = 8591, CoinItemId = 23633, CoinCount = 5 }];

        await Assert.That(CSBuyItemsPacket.Sells(functions, 8591, (_, _) => true)).IsFalse();
    }

    [Test]
    public async Task CoinOffer_FindsWhatTheObjectSellsForCoins()
    {
        var wagon = new DoodadFuncPurchase { ItemId = 19472, CoinItemId = 23633, CoinCount = 50 };
        var boat = new DoodadFuncPurchase { ItemId = 6000, CoinItemId = 23633, CoinCount = 30 };
        var chair = new DoodadFuncPurchase { ItemId = 8591 };

        await Assert.That(CSBuyItemsPacket.CoinOffer([null, chair, wagon], 19472)).IsSameReferenceAs(wagon);
        await Assert.That(CSBuyItemsPacket.CoinOffer([null, chair, wagon], 0)).IsSameReferenceAs(wagon);
        await Assert.That(CSBuyItemsPacket.CoinOffer([wagon, boat], 6000)).IsSameReferenceAs(boat);
        await Assert.That(CSBuyItemsPacket.CoinOffer([wagon, boat], 0)).IsNull();
        await Assert.That(CSBuyItemsPacket.CoinOffer([chair, wagon], 8591)).IsNull();
        await Assert.That(CSBuyItemsPacket.CoinOffer([chair], 0)).IsNull();
    }

    [Test]
    public async Task Sells_ObjectWithoutAShop_SellsNothing()
    {
        await Assert.That(CSBuyItemsPacket.Sells([new DoodadFuncUse()], 8591, (_, _) => true)).IsFalse();
        await Assert.That(CSBuyItemsPacket.Sells([], 8591, (_, _) => true)).IsFalse();
    }
}
