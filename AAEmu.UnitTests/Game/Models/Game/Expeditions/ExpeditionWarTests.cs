using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Models.Game.Expeditions;

public class ExpeditionWarTests
{
    private const FactionsEnum First = (FactionsEnum)5001;
    private const FactionsEnum Second = (FactionsEnum)5002;
    private static readonly DateTime s_now = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

    private static ExpeditionWar MakeWar() => new()
    {
        Id = 1, DeclarerId = First, DeclarerName = "First", DefenderId = Second, DefenderName = "Second", DeclaredAt = s_now, EndsAt = s_now.AddHours(1)
    };

    private static Expedition MakeGuild(uint id, uint level)
    {
        var guild = new Expedition { Id = (FactionsEnum)id, Name = $"Guild{id}" };
        for (var next = 2u; next <= level; next++)
            guild.Progress.TryRaise(new ExpeditionLevel(next, 0, 0, 0, 0, 0), false);
        return guild;
    }

    [Test]
    [Arguments(10, 9, 1)]
    [Arguments(9, 10, 2)]
    [Arguments(9, 0, 0)]
    [Arguments(12, 12, 0)]
    public async Task Result_NeedsTenKillsAndMoreThanTheEnemy(int declarer, int defender, int result)
    {
        var war = MakeWar();
        war.DeclarerKills = declarer;
        war.DefenderKills = defender;

        await Assert.That((int)war.Result).IsEqualTo(result);
        await Assert.That(war.GetOutcomeFor(First)).IsEqualTo(result == 0 ? 0 : result == 1 ? 1 : -1);
        await Assert.That(war.GetOutcomeFor(Second)).IsEqualTo(-war.GetOutcomeFor(First));
    }

    [Test]
    public async Task AddKill_CountsForTheKillersGuild()
    {
        var war = MakeWar();
        war.AddKill(First, 1, "Anna", [1, 2, 3], 10);
        war.AddKill(First, 2, "Bea", [1, 2, 3], 10);
        war.AddKill(First, 2, "Bea", [1, 2, 3], 11);
        war.AddKill(Second, 10, "Zoe", [4, 5, 6], 1);

        await Assert.That((war.DeclarerKills, war.DefenderKills)).IsEqualTo((3, 1));
        await Assert.That(string.Join(",", war.GetKillers(First).Select(killer => $"{killer.Name}{killer.Kills}"))).IsEqualTo("Bea2,Anna1");
        await Assert.That(war.HasFought(11)).IsTrue();
        await Assert.That(war.HasFought(12)).IsFalse();
    }

    [Test]
    public async Task ScorePacket_ShowsEachGuildItsOwnSide()
    {
        var war = MakeWar();
        war.AddKill(First, 1, "Anna", [1, 2, 3], 10);

        var own = new SCExpeditionWarKillScorePacket(new ExpeditionWarScore(war, First, s_now)).Write(new PacketStream()).GetBytes();
        var enemy = new SCExpeditionWarKillScorePacket(new ExpeditionWarScore(war, Second, s_now)).Write(new PacketStream()).GetBytes();

        await Assert.That(own.Length).IsEqualTo(16 + 10 * 6 + 1);
        await Assert.That(enemy.Length).IsEqualTo(16 + 10 * 6 + 1 + 4 + 2 + 4 + 2 + 3);
        await Assert.That((BitConverter.ToInt64(own), BitConverter.ToInt32(own, 8), BitConverter.ToInt32(own, 12))).IsEqualTo((3600000L, 1, 0));
        await Assert.That((BitConverter.ToInt32(enemy, 8), BitConverter.ToInt32(enemy, 12))).IsEqualTo((0, 1));
    }

    [Test]
    [Arguments(3u, 3u, false, false, false, null)]
    [Arguments(2u, 3u, false, false, false, "Only guilds")]
    [Arguments(3u, 2u, false, false, false, "Only guilds")]
    [Arguments(3u, 3u, true, false, false, "already at war")]
    [Arguments(3u, 3u, false, true, false, "Your guild is under protection")]
    [Arguments(3u, 3u, false, false, true, "Guild2 is under protection")]
    public async Task GetObstacle_TellsWhyThereIsNoWar(uint ownLevel, uint targetLevel, bool hasWar, bool ownProtected, bool targetProtected, string expected)
    {
        var own = MakeGuild(1, ownLevel);
        var target = MakeGuild(2, targetLevel);
        target.War = hasWar ? MakeWar() : null;
        own.ProtectTime = ownProtected ? s_now.AddHours(1) : DateTime.MinValue;
        target.ProtectTime = targetProtected ? s_now.AddHours(1) : DateTime.MinValue;

        var obstacle = ExpeditionWars.GetObstacle(own, target, s_now);

        if (expected == null)
            await Assert.That(obstacle).IsNull();
        else
            await Assert.That(obstacle).Contains(expected);
    }

    [Test]
    public async Task GetObstacle_WithoutAnotherGuild_IsAnObstacle()
    {
        var own = MakeGuild(1, 5);

        await Assert.That(ExpeditionWars.GetObstacle(own, null, s_now)).IsNotNull();
        await Assert.That(ExpeditionWars.GetObstacle(own, own, s_now)).IsNotNull();
    }

    [Test]
    public async Task Wars_KeepTheRecordAndRaiseTheFee()
    {
        var stored = 0;
        var wars = new ExpeditionWars { Store = _ => stored++, StoreExpedition = _ => { } };
        var (own, target) = (MakeGuild(5001, 3), MakeGuild(5002, 3));
        var fee = wars.GetFee(own.Id, target.Id, s_now);

        var war = wars.Begin(own, target, s_now);
        await Assert.That(ReferenceEquals(own.War, war) && ReferenceEquals(target.War, war)).IsTrue();
        await Assert.That(wars.GetRecord(own.Id)).IsEqualTo((0, 0, 0));
        war.DefenderKills = 10;
        wars.End(war, s_now.AddMinutes(5));
        wars.End(war, s_now.AddMinutes(6));

        await Assert.That(war.IsFinished).IsTrue();
        await Assert.That(war.EndsAt).IsEqualTo(s_now.AddMinutes(5));
        await Assert.That(stored).IsEqualTo(2);
        await Assert.That(wars.GetRecord(own.Id)).IsEqualTo((0, 1, 0));
        await Assert.That(wars.GetRecord(target.Id)).IsEqualTo((1, 0, 0));
        await Assert.That(wars.GetFee(own.Id, target.Id, s_now)).IsEqualTo(fee * 2);
        await Assert.That(wars.GetFee(target.Id, own.Id, s_now)).IsEqualTo(fee);
        await Assert.That(wars.GetFee(own.Id, target.Id, s_now.AddDays(1))).IsEqualTo(fee);
    }
}
