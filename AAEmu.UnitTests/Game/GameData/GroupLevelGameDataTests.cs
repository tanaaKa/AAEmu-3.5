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
                CREATE TABLE expedition_levels(id INTEGER, total_exp INTEGER, daily_exp INTEGER, member_limit INTEGER, summon_limit INTEGER);
                CREATE TABLE expedition_level_buffs(id INTEGER, buff_id INTEGER, expedition_level_id INTEGER);
                CREATE TABLE expedition_level_reqs(id INTEGER, amount INTEGER, expedition_level_id INTEGER, item_id INTEGER);
                CREATE TABLE family_levels(id INTEGER, level INTEGER, exp INTEGER, buff_id INTEGER);
                CREATE TABLE family_member_limits(id INTEGER, count INTEGER, item_id INTEGER, item_count INTEGER);
                CREATE TABLE family_roles(id INTEGER, icon_id INTEGER, role_count INTEGER, role_name TEXT);
                CREATE TABLE content_configs(id INTEGER, value INTEGER);
                INSERT INTO family_member_limits VALUES(2, 10, 42262, 1), (1, 9, 42262, 1);
                INSERT INTO family_roles VALUES(4, 14509, 5, 'Cute');
                INSERT INTO content_configs VALUES(94, 1000000);
                INSERT INTO expedition_levels VALUES(1, 0, 0, 100, 10), (2, 10000, 0, 100, 10), (9, 7800000, 0, 120, 16);
                INSERT INTO expedition_level_buffs VALUES(7, 15777, 1), (8, 15778, 2);
                INSERT INTO expedition_level_reqs VALUES(1, 1, 2, 38658);
                INSERT INTO family_levels VALUES(1, 1, 0, 20311), (2, 2, 15000, 20539);
                """;
            command.ExecuteNonQuery();
        }

        var data = new GroupLevelGameData();
        data.Load(connection, connection);

        await Assert.That(data.GetExpeditionLevel(2)).IsEqualTo(new ExpeditionLevel(2, 10000, 0, 15778, 38658, 1));
        await Assert.That(data.GetExpeditionLevel(9)).IsEqualTo(new ExpeditionLevel(9, 7800000, 0, 0, 0, 0, 120, 16));
        await Assert.That(data.GetExpeditionLevel(3)).IsNull();
        await Assert.That(data.GetFamilyLevel(14999).BuffId).IsEqualTo(20311u);
        await Assert.That(data.GetFamilyLevel(15000).Level).IsEqualTo(2u);
        await Assert.That(data.FamilyMemberLimits.Select(limit => limit.Count).SequenceEqual([9, 10])).IsTrue();
        await Assert.That(data.FamilyRoles[4]).IsEqualTo(5);
        await Assert.That(data.GetSetting(94, 5)).IsEqualTo(1000000);
        await Assert.That(data.GetSetting(95, 5)).IsEqualTo(5);
    }
}
