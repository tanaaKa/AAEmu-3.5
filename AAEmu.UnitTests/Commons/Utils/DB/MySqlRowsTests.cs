using AAEmu.Commons.Utils.DB;

namespace AAEmu.UnitTests.Commons.Utils.DB;

public class MySqlRowsTests
{
    [Test]
    public async Task CommandText_SeveralRows_NumbersTheValuesThrough()
    {
        var text = MySqlRows.CommandText("REPLACE INTO friends(`id`,`owner`)", [[1u, 2u], [3u, 4u]]);

        await Assert.That(text).IsEqualTo("REPLACE INTO friends(`id`,`owner`) VALUES (@v0,@v1),(@v2,@v3)");
    }

    [Test]
    public async Task CommandText_Suffix_FollowsTheValues()
    {
        var text = MySqlRows.CommandText("INSERT INTO skills(`id`)", [[1u]], "ON DUPLICATE KEY UPDATE level = VALUES(level)");

        await Assert.That(text).IsEqualTo("INSERT INTO skills(`id`) VALUES (@v0) ON DUPLICATE KEY UPDATE level = VALUES(level)");
    }

    [Test]
    public async Task Write_NoRows_NeedsNoConnection()
    {
        await Assert.That(() => MySqlRows.Write(null, null, "REPLACE INTO friends(`id`)", [])).ThrowsNothing();
    }
}
