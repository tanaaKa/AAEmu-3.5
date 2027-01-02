using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Indun;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class IndunManagerTests
{
    [Test]
    public void Initialize_SubscribesToTickManager()
    {
        var mockTick = Mock.Of<ITickManager>();
        mockTick.OnTick.Returns(new TickManager.TickEventHandler());
        var manager = new IndunManager(mockTick.Object, Mock.Of<IWorldManager>().Object, Mock.Of<IZoneManager>().Object, Mock.Of<ITeamManager>().Object);
        manager.Initialize();

        mockTick.OnTick.WasCalled(Times.Once);
    }

    [Test]
    public async Task ClearEntryHistory_LimitReached_OnlyThatPlayerMayEnterAgain()
    {
        var manager = new IndunManager(Mock.Of<ITickManager>().Object, Mock.Of<IWorldManager>().Object, Mock.Of<IZoneManager>().Object, Mock.Of<ITeamManager>().Object);
        var zone = new IndunZone { ZoneGroupId = 50, EnterCount = 1 };
        manager.AddEntry(1, 50);
        manager.AddEntry(2, 50);

        manager.ClearEntryHistory(1);

        await Assert.That(manager.CheckEntryAttemptCount(1, 50, zone)).IsTrue();
        await Assert.That(manager.CheckEntryAttemptCount(2, 50, zone)).IsFalse();
    }

    [Test]
    public async Task VisitCount_EveryChange_ReachesTheClientWithTheKeyOfTheZone()
    {
        var sent = new List<string>();
        var player = new Character(null) { Id = 1, Name = "Tester" };
        player.Connection = new GameConnection(new BotSession
        {
            SkipEncoding = true,
            PacketObserver = packet =>
            {
                if (packet is SCInstanceVisitCountChangePacket)
                    sent.Add(Convert.ToHexString(packet.Write(new PacketStream()).GetBytes()));
            }
        });
        var worlds = Mock.Of<IWorldManager>();
        worlds.GetCharacterById(1).Returns(player);
        var zones = Mock.Of<IZoneManager>();
        zones.GetZoneKeysInZoneGroupById(45).Returns([236]);
        var manager = new IndunManager(Mock.Of<ITickManager>().Object, worlds.Object, zones.Object, Mock.Of<ITeamManager>().Object);

        manager.SendVisitCounts(player);
        await Assert.That(sent.Count).IsEqualTo(0);

        manager.AddEntry(1, 45);
        manager.AddEntry(1, 45);
        manager.SendVisitCounts(player);
        manager.ForgetOldEntries(DateTime.UtcNow.AddHours(3));
        manager.ForgetOldEntries(DateTime.UtcNow.AddHours(5));
        manager.AddEntry(1, 45);
        manager.ClearEntryHistory(1);

        // Zone key 236, no battlefield, used entries
        var expected = new[] { 1, 2, 2, 0, 1, 0 }.Select(count => $"EC00000000000000{count:X2}000000");
        await Assert.That(string.Join(" ", sent)).IsEqualTo(string.Join(" ", expected));
    }
}
