using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.CashShop;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

[NotInParallel]
public class CSICSGoodsListPacketTests
{
    // Padding of a real client packet from a server log
    private static readonly byte[] s_randomPadding = [0x3f, 0x22, 0x94, 0x18, 0xa1, 0x1d, 0xa8, 0x00];

    private readonly SingletonScope _managers = new();
    private readonly List<GamePacket> _received = [];
    private CashShopManager _shop;

    [Before(Test)]
    public void Setup() => _shop = _managers.Install(new CashShopManager(null, null, null));

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    [Arguments((byte)1, 8)]
    [Arguments((byte)2, 2)]
    public async Task Read_RandomPadding_SendsRequestedPage(byte page, int expectedItems)
    {
        for (var i = 0u; i < 10; i++)
            AddItem(2, 3, i + 1, 1);

        Request(2, 3, page, s_randomPadding);

        var goods = Bodies<SCICSGoodListPacket>();
        await Assert.That(goods.Count).IsEqualTo(expectedItems);
        await Assert.That(goods.All(body => body[1] == page && body[2] == 2)).IsTrue();
        await AssertOnlyLastIsMarked(goods);
        await AssertOnlyLastIsMarked(Bodies<SCICSGoodDetailPacket>());
    }

    [Test]
    public async Task Read_PagePastTheEnd_SendsLastPage()
    {
        for (var i = 0u; i < 10; i++)
            AddItem(2, 3, i + 1, 1);

        Request(2, 3, 9, new byte[8]);

        var goods = Bodies<SCICSGoodListPacket>();
        await Assert.That(goods.Count).IsEqualTo(2);
        await Assert.That(goods[0][1]).IsEqualTo((byte)2);
    }

    [Test]
    public async Task Read_LastItemHasNoDetails_LastDetailIsStillMarked()
    {
        AddItem(2, 3, 1, 2);
        AddItem(2, 3, 2, 0);

        Request(2, 3, 1, new byte[8]);

        var details = Bodies<SCICSGoodDetailPacket>();
        await Assert.That(details.Count).IsEqualTo(2);
        await AssertOnlyLastIsMarked(details);
    }

    [Test]
    public async Task Read_TabWithoutItems_SendsNothing()
    {
        AddItem(2, 3, 1, 1);

        Request(2, 4, 1, new byte[8]);

        await Assert.That(_received.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(100u, 60u, 60u)]
    [Arguments(100u, 0u, 100u)]
    public async Task Read_ItemWithDiscount_ListHasDiscountPrice(uint price, uint discountPrice, uint cost)
    {
        AddItem(2, 3, 1, 1);
        var sku = _shop.MenuItems[0].ShopItem.FirstSku;
        sku.Price = price;
        sku.DiscountPrice = discountPrice;

        Request(2, 3, 1, new byte[8]);

        await Assert.That(BitConverter.ToUInt32(Bodies<SCICSGoodListPacket>()[0].AsSpan(^4))).IsEqualTo(discountPrice);
        await Assert.That(sku.Cost).IsEqualTo(cost);
    }

    private static async Task AssertOnlyLastIsMarked(List<byte[]> bodies)
    {
        await Assert.That(bodies.Count).IsGreaterThan(0);
        for (var i = 0; i < bodies.Count; i++)
            await Assert.That(bodies[i][0]).IsEqualTo((byte)(i == bodies.Count - 1 ? 1 : 0));
    }

    private void AddItem(byte mainTab, byte subTab, uint shopId, uint details)
    {
        var item = new IcsItem { ShopId = shopId, Name = "Item" };
        for (var i = 0u; i < details; i++)
            item.Skus.Add(shopId * 100 + i, new IcsSku { Sku = shopId * 100 + i, ShopId = shopId });
        _shop.MenuItems.Add(new IcsMenu { MainTab = mainTab, SubTab = subTab, ShopItem = item });
    }

    private void Request(byte mainTab, byte subTab, byte page, byte[] padding)
    {
        var stream = new PacketStream();
        stream.Write(mainTab);
        stream.Write(subTab);
        stream.Write(page);
        stream.Write(padding);
        stream.Pos = 0;
        var connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = _received.Add });
        new CSICSGoodsListPacket { Connection = connection }.Read(stream);
    }

    private List<byte[]> Bodies<T>() where T : GamePacket =>
        _received.OfType<T>().Select(packet => packet.Write(new PacketStream()).GetBytes()).ToList();
}
