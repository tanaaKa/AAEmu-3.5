using AAEmu.Game.GameData;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.GameData;

public class GroupLevelGameDataTests
{
    [Test]
    public async Task Load_JoinsBuffsAndRibbonsToTheLevels()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE expedition_levels(id INTEGER, total_exp INTEGER, daily_exp INTEGER);
                CREATE TABLE expedition_level_buffs(id INTEGER, buff_id INTEGER, expedition_level_id INTEGER);
                CREATE TABLE expedition_level_reqs(id INTEGER, amount INTEGER, expedition_level_id INTEGER, item_id INTEGER);
                CREATE TABLE family_levels(id INTEGER, level INTEGER, exp INTEGER, buff_id INTEGER);
                INSERT INTO expedition_levels VALUES(1, 0, 0), (2, 10000, 0), (9, 7800000, 0);
                INSERT INTO expedition_level_buffs VALUES(7, 15777, 1), (8, 15778, 2);
                INSERT INTO expedition_level_reqs VALUES(1, 1, 2, 38658);
                INSERT INTO family_levels VALUES(1, 1, 0, 20311), (2, 2, 15000, 20539);
                """;
            command.ExecuteNonQuery();
        }

        var data = new GroupLevelGameData();
        data.Load(connection, connection);

        await Assert.That(data.GetExpeditionLevel(2)).IsEqualTo(new ExpeditionLevel(2, 10000, 0, 15778, 38658, 1));
        await Assert.That(data.GetExpeditionLevel(9)).IsEqualTo(new ExpeditionLevel(9, 7800000, 0, 0, 0, 0));
        await Assert.That(data.GetExpeditionLevel(3)).IsNull();
        await Assert.That(data.GetFamilyLevel(14999).BuffId).IsEqualTo(20311u);
        await Assert.That(data.GetFamilyLevel(15000).Level).IsEqualTo(2u);
    }
}
