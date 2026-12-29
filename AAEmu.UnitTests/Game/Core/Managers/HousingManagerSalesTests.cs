using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.World.Transform;
using AAEmu.Game.Models.Game.World.Zones;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class HousingManagerSalesTests
{
    [Test]
    public async Task GetHousesForSale_OnlyOffersOfTheZoneGroupThatThePlayerMayBuy()
    {
        var zones = Mock.Of<IZoneManager>();
        zones.GetZoneByKey(21).Returns(new Zone { GroupId = 19 });
        zones.GetZoneByKey(22).Returns(new Zone { GroupId = 20 });
        var manager = new HousingManager(null, null, null, null, null, null, null, null, null, null, null, zones.Object, null, null);
        var houses = new ConcurrentDictionary<uint, House>();
        typeof(HousingManager).GetField("_houses", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(manager, houses);
        Add(1, 21, 500);
        Add(2, 21, 0);
        Add(3, 22, 500);
        Add(4, 21, 500, 7);
        Add(5, 21, 500, 8);

        await Assert.That(manager.GetHousesForSale(19, 7).Select(house => house.Id).Order()).IsEquivalentTo([1u, 4u]);

        void Add(uint id, uint zone, uint price, uint buyer = 0)
        {
            var house = new House { Id = id, SellPrice = price, SellToPlayerId = buyer };
            typeof(Transform).GetField("_zoneId", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(house.Transform, zone);
            houses[id] = house;
        }
    }

    [Test]
    public async Task TradeListPacket_WithoutHouses_HasOnlyItsHeader()
    {
        var stream = new SCHousingTradeListPacket(true, true, []).Write(new PacketStream());

        await Assert.That(stream.GetBytes()).IsEquivalentTo(new byte[] { 0, 0, 0, 0, 1, 1 });
    }

    [Test]
    public async Task TradeListPacket_OneHouse_HasAllFields()
    {
        var info = new SCHousingTradeListPacket.HousingTradeInfo(40, 0, "Hut", 3, 654, 500, new Vector3(100f, 200f, 30f), 21, 9);

        var stream = new SCHousingTradeListPacket(true, true, [info]).Write(new PacketStream());

        await Assert.That(stream.Count).IsEqualTo(6 + 4 + 4 + 2 + 3 + 2 + 4 + 8 + 9 + 4 + 4);
    }

    [Test]
    public async Task Request_ReadsTheZoneGroupAndIgnoresThePadding()
    {
        var stream = new PacketStream();
        stream.Write((ushort)0x5d);
        stream.Write(new byte[] { 1, 2, 3 });
        stream.Rollback();
        var packet = new CSRequestHousingTradeListPacket { Connection = new(null) };

        packet.Read(stream);

        await Assert.That(packet.ZoneGroupId).IsEqualTo((ushort)0x5d);
    }
}
