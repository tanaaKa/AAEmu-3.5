using AAEmu.Commons.Utils.DB;

namespace AAEmu.UnitTests.Commons.Utils.DB;

public class MySqlBatchTests
{
    private const string Insert = "REPLACE INTO abilities(`id`,`exp`,`owner`)";

    /// <summary>One save of an owner, returns how many rows it would write</summary>
    private static int Save(MySqlSavedParts owner, bool isCommitted, bool force, params object[][] rows)
    {
        using var batch = MySqlBatch.Start();
        batch.Owner = owner;
        MySqlRows.WriteChanged(null, null, Insert, rows, force: force);
        batch.Dispose();
        if (isCommitted)
            batch.Committed();
        return batch.Rows;
    }

    [Test]
    public async Task Write_WhileGathering_KeepsTheRowsOfAllOwners()
    {
        using var batch = MySqlBatch.Start();
        MySqlRows.Write(null, null, Insert, [[1, 10, 1u]]);
        MySqlRows.Write(null, null, Insert, [[1, 20, 2u]]);
        var rows = batch.Rows;
        batch.Dispose();

        await Assert.That(rows).IsEqualTo(2);
        await Assert.That(MySqlBatch.Current).IsNull();
    }

    [Test]
    public async Task WriteChanged_SameRowsAfterCommit_WritesNothing()
    {
        var owner = new MySqlSavedParts();

        await Assert.That(Save(owner, true, false, [1, 10, 1u])).IsEqualTo(1);
        await Assert.That(Save(owner, true, false, [1, 10, 1u])).IsEqualTo(0);
        await Assert.That(Save(owner, true, false, [1, 11, 1u])).IsEqualTo(1);
    }

    [Test]
    public async Task WriteChanged_SaveThatWasNotCommitted_WritesAgain()
    {
        var owner = new MySqlSavedParts();

        await Assert.That(Save(owner, false, false, [1, 10, 1u])).IsEqualTo(1);
        await Assert.That(Save(owner, true, false, [1, 10, 1u])).IsEqualTo(1);
    }

    [Test]
    public async Task WriteChanged_RowsWereDeletedMeanwhile_WritesTheSameRowsAgain()
    {
        var owner = new MySqlSavedParts();
        Save(owner, true, false, [1, 10, 1u]);

        await Assert.That(Save(owner, true, true, [1, 10, 1u])).IsEqualTo(1);
    }

    [Test]
    public async Task Committed_OwnerWasWrittenOnTheSpotMeanwhile_DoesNotCountAsSaved()
    {
        var owner = new MySqlSavedParts();
        var batch = MySqlBatch.Start();
        batch.Owner = owner;
        MySqlRows.WriteChanged(null, null, Insert, [[1, 10, 1u]]);
        batch.Dispose();
        owner.Forget();
        batch.Committed();

        await Assert.That(Save(owner, true, false, [1, 10, 1u])).IsEqualTo(1);
    }

    [Test]
    public async Task IsSaved_NoValueAndEmptyText_AreDifferent()
    {
        var owner = new MySqlSavedParts();
        Save(owner, true, false, [1, DBNull.Value, 1u]);

        await Assert.That(Save(owner, true, false, [1, "", 1u])).IsEqualTo(1);
    }

    [Test]
    public async Task DeleteRows_WhileGathering_SendsNothingYet()
    {
        using var batch = MySqlBatch.Start();

        // Without a connection sending anything would throw
        MySqlRows.DeleteRows(null, null, "DELETE FROM quests WHERE (`owner`,`template_id`)", [[1u, 5u]]);
        MySqlRows.DeleteRows(null, null, "DELETE FROM quests WHERE (`owner`,`template_id`)", [[2u, 6u]]);

        await Assert.That(batch.Commands).IsEqualTo(0);
        await Assert.That(batch.Rows).IsEqualTo(0);
    }

    [Test]
    public async Task DeleteText_SeveralKeys_NumbersEveryValue()
    {
        var text = MySqlRows.DeleteText("DELETE FROM quests WHERE (`owner`,`template_id`)", [[1u, 5u], [2u, 6u]]);

        await Assert.That(text).IsEqualTo("DELETE FROM quests WHERE (`owner`,`template_id`) IN ((@v0,@v1),(@v2,@v3))");
    }
}
