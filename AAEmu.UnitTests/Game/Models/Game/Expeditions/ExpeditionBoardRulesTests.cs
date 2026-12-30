using AAEmu.Commons.Network;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.UnitTests.Game.Models.Game.Expeditions;

public class ExpeditionBoardRulesTests
{
    private static ExpeditionBoardRow Row(uint id, string name, int level = 1, short interest = 1, int members = 5, bool hasApplied = false) =>
        new(id, name, level, "Leader", "Text", DateTime.UnixEpoch.AddDays(id), DateTime.UnixEpoch.AddYears(80), interest, members, hasApplied);

    private static readonly ExpeditionBoardRow[] s_board =
        [Row(1, "Anchor", 1, 1, 20), Row(2, "Bramble", 3, 2, 10, true), Row(3, "Cinder", 5, 6, 30), Row(4, "anvil", 8, 32, 1)];

    [Test]
    [Arguments(false, 0, 0u, 0u, "", 1, "4,3,2,1")]
    [Arguments(true, 0, 0u, 0u, "", 1, "2")]
    [Arguments(false, 2, 0u, 0u, "", 1, "3,2")]
    [Arguments(false, 63, 0u, 0u, "", 1, "4,3,2,1")]
    [Arguments(false, 0, 3u, 5u, "", 1, "3,2")]
    [Arguments(false, 0, 0u, 0u, " AN ", 1, "4,1")]
    [Arguments(false, 0, 0u, 0u, "", 2, "3,1,2,4")]
    [Arguments(false, 0, 0u, 0u, "", 3, "4,3,2,1")]
    [Arguments(false, 0, 0u, 0u, "", 4, "1,4,2,3")]
    public async Task Search_FiltersAndSorts(bool onlyApplied, int interest, uint from, uint to, string name, int sort, string expected)
    {
        var (total, page, rows) = ExpeditionBoardRules.Search(s_board, new ExpeditionBoardQuery(onlyApplied, 1, (ushort)interest, from, to, name, (byte)sort));

        await Assert.That(string.Join(",", rows.Select(row => row.ExpeditionId))).IsEqualTo(expected);
        await Assert.That(total).IsEqualTo(rows.Count);
        await Assert.That(page).IsEqualTo(1);
    }

    [Test]
    [Arguments(0, 1, 15)]
    [Arguments(2, 2, 5)]
    [Arguments(99, 2, 5)]
    public async Task Search_CutsOutOnePage(int asked, int shown, int count)
    {
        var board = Enumerable.Range(1, 20).Select(i => Row((uint)i, $"Guild{i}"));

        var (total, page, rows) = ExpeditionBoardRules.Search(board, new ExpeditionBoardQuery(false, asked, 0, 0, 0, null, 0));

        await Assert.That((total, page, rows.Count)).IsEqualTo((20, shown, count));
    }

    [Test]
    public async Task BoardPacket_AlwaysHasFifteenRows()
    {
        var empty = new SCExpeditionRecruitmentsGetPacket(0, 1, [], 0).Write(new PacketStream()).Count;
        var one = new SCExpeditionRecruitmentsGetPacket(1, 1, [Row(7, "Guild")], 2).Write(new PacketStream()).Count;

        // An empty row has 4 + 2 + 4 + 2 + 2 + 8 + 8 + 2 + 4 + 1 bytes
        await Assert.That(empty).IsEqualTo(12 + 15 * 37 + 1);
        await Assert.That(one - empty).IsEqualTo("GuildLeaderText".Length);
    }

    [Test]
    public async Task ApplicantsPacket_AlwaysHasFiftyRows()
    {
        var empty = new SCExpeditionApplicantsGetPacket(9, []).Write(new PacketStream()).Count;
        var one = new SCExpeditionApplicantsGetPacket(9, [new ExpeditionApplication(5, 6, "Anna", 30, 0, 101, "Hello", DateTime.UtcNow)]).Write(new PacketStream()).Count;

        await Assert.That(empty).IsEqualTo(8 + 50 * 22);
        await Assert.That(one - empty).IsEqualTo("AnnaHello".Length);
    }
}
