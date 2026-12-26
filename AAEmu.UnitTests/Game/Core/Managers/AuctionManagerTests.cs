using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Auction;
using AAEmu.Game.Models.Game.Auction.Templates;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class AuctionManagerTests
{
    // The 3.5 search result at 0x4F37C, with the seller's name replaced by Oak.
    private const string LotBody =
        "997B15000000000008" +
        "8A6E0000035329B3551B0000030001000000000000000000000000000000000000000001000000000000000000000000000000000000000000000000" +
        "FF9533000003004F616BE0930400801A060091AF9E5F00000000E8030000FF0000000000000000000000000000";

    [Test]
    public async Task AuctionLot_RoundTripsTheCapturedChargeAndBidFields()
    {
        var bytes = Convert.FromHexString(LotBody);
        var input = new PacketStream(bytes);
        var lot = new AuctionLot();

        lot.Read(input);

        await Assert.That(input.Pos).IsEqualTo(bytes.Length);
        await Assert.That(lot.PostDate).IsEqualTo(DateTimeOffset.FromUnixTimeSeconds(0x5F9EAF91).UtcDateTime);
        await Assert.That(lot.ChargePercent).IsEqualTo(1000);
        await Assert.That(lot.BidWorldId).IsEqualTo((byte)255);
        var payload = new SCAuctionPostedPacket(lot).Write(new PacketStream()).GetBytes();
        await Assert.That(Convert.ToHexString(payload)).IsEqualTo(LotBody);
    }

    [Test]
    [Arguments(0, 6, 4000)]
    [Arguments(3, 48, 16000)]
    [Arguments(8, 6, 4000)]
    [Arguments(9, 12, 8000)]
    [Arguments(10, 24, 12000)]
    [Arguments(11, 48, 16000)]
    public async Task CreateAuctionLot_UsesTheSelectedDurationAndDeposit(int wireDuration, int hours, int fee)
    {
        var manager = new AuctionManager(null, null, Mock.Of<IAuctionIdManager>().Object, null, null, null);
        var duration = (AuctionDuration)wireDuration;

        var lot = manager.CreateAuctionLot(1, "Oak", null, 300_000, 400_000, duration);

        await Assert.That(lot.Duration).IsEqualTo(duration);
        await Assert.That(lot.EndTime - lot.PostDate).IsEqualTo(TimeSpan.FromHours(hours));
        await Assert.That(AuctionManager.CalculateListingFee(lot)).IsEqualTo(fee);
    }

    [Test]
    [Arguments((byte)0, (byte)0, 2)]
    [Arguments((byte)3, (byte)0, 1)]
    [Arguments((byte)0, (byte)4, 1)]
    [Arguments((byte)5, (byte)4, 0)]
    public async Task SearchAuctionLots_WithAKeyword_KeepsCategoryAndGrade(byte category, byte grade, int found)
    {
        var sword = new ItemTemplate { Id = 1, Name = "Iron Sword", AuctionSettings = new AuctionSettings(3, 0, 0, 0, true) };
        var shield = new ItemTemplate { Id = 2, Name = "Iron Shield", AuctionSettings = new AuctionSettings(5, 0, 0, 0, true) };
        var items = Mock.Of<IItemManager>();
        items.GetTemplate(1).Returns(sword);
        items.GetTemplate(2).Returns(shield);
        var manager = new AuctionManager(items.Object, null, null, new LocalizationManager(), null, null);
        manager.AuctionLots[1] = new AuctionLot { Id = 1, ClientName = "", BidderName = "", Item = new Item(0, 11, sword, 1) { Grade = 4 } };
        manager.AuctionLots[2] = new AuctionLot { Id = 2, ClientName = "", BidderName = "", Item = new Item(0, 12, shield, 1) { Grade = 2 } };
        var received = new List<GamePacket>();
        var player = new Character(null) { Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = received.Add }) };

        manager.SearchAuctionLots(player, new AuctionSearch { Keyword = "iron", CategoryA = category, Grade = grade });

        var answer = new PacketStream(received.OfType<SCAuctionSearchedPacket>().Single().Write(new PacketStream()).GetBytes());
        _ = answer.ReadInt32(); // page
        await Assert.That(answer.ReadInt32()).IsEqualTo(found);
    }

    [Test]
    public async Task AuctionLot_MapsAuctionHouseColumns()
    {
        var lotType = typeof(AuctionLot);
        await Assert.That(lotType.GetProperty("Id")).IsNotNull();
        await Assert.That(lotType.GetProperty("Duration")).IsNotNull();
        await Assert.That(lotType.GetProperty("Item")).IsNotNull();
        await Assert.That(lotType.GetProperty("PostDate")).IsNotNull();
        await Assert.That(lotType.GetProperty("EndTime")).IsNotNull();
        await Assert.That(lotType.GetProperty("WorldId")).IsNotNull();
        await Assert.That(lotType.GetProperty("ClientId")).IsNotNull();
        await Assert.That(lotType.GetProperty("ClientName")).IsNotNull();
        await Assert.That(lotType.GetProperty("StartMoney")).IsNotNull();
        await Assert.That(lotType.GetProperty("DirectMoney")).IsNotNull();
        await Assert.That(lotType.GetProperty("BidWorldId")).IsNotNull();
        await Assert.That(lotType.GetProperty("BidderId")).IsNotNull();
        await Assert.That(lotType.GetProperty("BidderName")).IsNotNull();
        await Assert.That(lotType.GetProperty("BidMoney")).IsNotNull();
        await Assert.That(lotType.GetProperty("Extra")).IsNotNull();
    }
}
