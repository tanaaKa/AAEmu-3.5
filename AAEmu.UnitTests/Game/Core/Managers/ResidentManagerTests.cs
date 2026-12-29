using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class ResidentManagerTests
{
    private const uint Zone = 5;

    private readonly List<(uint OwnerId, uint ZoneGroupId)> _homes = [(1, Zone), (2, Zone), (3, Zone), (1, 77)];
    private readonly Dictionary<uint, ResidentManager.Settlement> _letters = [];

    private ResidentManager CreateManager()
    {
        var manager = new ResidentManager
        {
            Homes = () => _homes,
            HasCenter = zoneGroupId => zoneGroupId == Zone,
            SendDividend = (characterId, settlement) => _letters.TryAdd(characterId, settlement)
        };
        foreach (var characterId in new uint[] { 1, 2, 3, 4 })
            manager.Refresh(characterId);
        return manager;
    }

    private static Character CreateCharacter(uint id) => new(null) { Id = id };

    [Test]
    public async Task Refresh_HouseInZoneWithCenter_MakesResident()
    {
        var manager = CreateManager();

        await Assert.That(manager.IsResident(1, Zone)).IsTrue();
        await Assert.That(manager.IsResident(1, 77)).IsFalse();
        await Assert.That(manager.IsResident(4, Zone)).IsFalse();
    }

    [Test]
    public async Task Refresh_LastHouseGone_TakesTheContributionToo()
    {
        var manager = CreateManager();
        manager.AddPoints(CreateCharacter(2), Zone, 10);

        _homes.Remove((2, Zone));
        manager.Refresh(2);
        var after = manager.IsResident(2, Zone);
        _homes.Add((2, Zone));
        manager.Refresh(2);

        await Assert.That(after).IsFalse();
        await Assert.That(manager.IsResident(2, Zone)).IsTrue();
        await Assert.That(manager.GetPoints(2, Zone)).IsEqualTo(0);
    }

    [Test]
    public async Task AddPoints_Stranger_GetsNothing()
    {
        var manager = CreateManager();

        manager.AddPoints(CreateCharacter(4), Zone, 10);

        await Assert.That(manager.GetPoints(4, Zone)).IsEqualTo(0);
    }

    [Test]
    public async Task TakeDonation_OnlyOnceAndForTheSameSkill()
    {
        var manager = CreateManager();
        manager.NoteDonation(1, 34123);

        await Assert.That(manager.TakeDonation(1, 34123)).IsTrue();
        await Assert.That(manager.TakeDonation(1, 34123)).IsFalse();

        manager.NoteDonation(1, 500);
        await Assert.That(manager.TakeDonation(1, 34123)).IsFalse();
    }

    [Test]
    public async Task PayOut_SharesByPointsAndStartsOver()
    {
        var manager = CreateManager();
        manager.AddPoints(CreateCharacter(1), Zone, 10);
        manager.AddPoints(CreateCharacter(2), Zone, 20);
        manager.AddFee(Zone, 1000, 10);

        manager.PayOut(Zone);

        await Assert.That(_letters.Count).IsEqualTo(2);
        await Assert.That(_letters[1].Dividend).IsEqualTo(33);
        await Assert.That(_letters[2].Dividend).IsEqualTo(66);
        await Assert.That(manager.GetPoints(1, Zone)).IsEqualTo(0);

        _letters.Clear();
        manager.PayOut(Zone);
        await Assert.That(_letters.Count).IsEqualTo(0);
    }

    [Test]
    public async Task PayOut_NobodyContributed_KeepsTheMoney()
    {
        var manager = CreateManager();
        manager.AddFee(Zone, 1000, 10);
        manager.PayOut(Zone);

        manager.AddPoints(CreateCharacter(3), Zone, 10);
        manager.PayOut(Zone);

        await Assert.That(_letters[3].Dividend).IsEqualTo(100);
    }

    [Test]
    public async Task PayOut_NoMoney_KeepsThePoints()
    {
        var manager = CreateManager();
        manager.AddPoints(CreateCharacter(3), Zone, 10);

        manager.PayOut(Zone);

        await Assert.That(_letters.Count).IsEqualTo(0);
        await Assert.That(manager.GetPoints(3, Zone)).IsEqualTo(10);
    }

    [Test]
    public async Task FormatDividend_HasTheOrderOfTheLetter()
    {
        var text = ResidentManager.FormatDividend(new ResidentManager.Settlement(5, 30, 10, 1000, 333));

        await Assert.That(text).IsEqualTo("body('5', '30', '10', '1000', '33', '333')");
    }

    [Test]
    [Arguments(100, 50, 100, 50L)]
    [Arguments(100, 50, 40, 50L)]
    [Arguments(100, 50, 150, 25L)]
    [Arguments(100, 90, 200, 0L)]
    public async Task NonRefundablePart_LeavesOutWhatAShopGivesBack(int price, int refund, int multiplier, long expected)
    {
        await Assert.That(CSBuyItemsPacket.NonRefundablePart(price, refund, multiplier)).IsEqualTo(expected);
    }

    [Test]
    public async Task ParseFilter_IgnoresPaddingAndNonsense()
    {
        await Assert.That(CSRefreshResidentMembersPacket.ParseFilter([1, 51, 0, 0, 0, 200, 9])).IsEqualTo((true, 51));
        await Assert.That(CSRefreshResidentMembersPacket.ParseFilter([0, 1, 0, 0, 0])).IsEqualTo((false, 1));
        await Assert.That(CSRefreshResidentMembersPacket.ParseFilter([7, 1, 0, 0, 0])).IsEqualTo((true, 1));
        await Assert.That(CSRefreshResidentMembersPacket.ParseFilter([1, 0, 0, 0, 200])).IsEqualTo((true, 1));
        await Assert.That(CSRefreshResidentMembersPacket.ParseFilter([1])).IsEqualTo((true, 1));
    }

    [Test]
    public async Task Packets_HaveTheSizeTheClientReads()
    {
        await Assert.That(new SCResidentMapPacket(5, true).Write(new PacketStream()).GetBytes()).IsEquivalentTo(new byte[] { 5, 0, 1 });
        await Assert.That(new SCResidentInfoPacket(5, 1, 10).Write(new PacketStream()).Count).IsEqualTo(10);
        await Assert.That(new SCResidentBalanceInfoPacket(5, 1, 2, 3, 4, 5).Write(new PacketStream()).Count).IsEqualTo(26);
        await Assert.That(new SCResidentInfoListPacket([new(5, 1, 2, 3)]).Write(new PacketStream()).Count).IsEqualTo(9 + 18);
        await Assert.That(new SCResidentMemberInfoPacket(5, 1, [new(1, 2, "Anna", 50, 0, true, false)]).Write(new PacketStream()).Count).IsEqualTo(11 + 4 + 4 + 6 + 1 + 4 + 1 + 1);
    }
}
