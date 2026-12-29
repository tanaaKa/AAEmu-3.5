using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Bots;
using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.GameData;

public class HousingAreaRulesTests
{
    private static SqliteConnection Open()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE housing_sizes (id INTEGER, garden_radius REAL);
            CREATE TABLE housing_areas (id INTEGER, housing_group_id INTEGER);
            CREATE TABLE housing_group_categories (id INTEGER, housing_group_id INTEGER, category_id INTEGER);
            INSERT INTO housing_sizes VALUES (1, 4.0), (2, 7.5);
            INSERT INTO housing_areas VALUES (10, 3), (11, NULL);
            INSERT INTO housing_group_categories VALUES (1, 3, 16);
            """;
        command.ExecuteNonQuery();
        return connection;
    }

    [Test]
    public async Task LoadGardenRadii_SizeTable_GivesTheRadiusOfEachSize()
    {
        using var connection = Open();

        var radii = HousingGameData.LoadGardenRadii(connection);

        await Assert.That(radii[1]).IsEqualTo(4f);
        await Assert.That(radii[2]).IsEqualTo(7.5f);
    }

    [Test]
    public async Task AreaTakes_OnlyTheCategoriesOfTheGroup()
    {
        using var connection = Open();
        var housing = new HousingGameData();
        housing.LoadAreaRules(connection);

        await Assert.That(housing.AreaTakes(10, 16)).IsTrue();
        await Assert.That(housing.AreaTakes(10, 1)).IsFalse();
        await Assert.That(housing.AreaTakes(11, 16)).IsFalse();
        await Assert.That(housing.AreaTakes(99, 16)).IsFalse();
    }

    [Test]
    public async Task BotLandRules_FarmsAndHomes_AreDifferentCategories()
    {
        for (var category = 0u; category < 40; category++)
            await Assert.That(BotLandRules.IsFarm(category) && BotLandRules.IsHome(category)).IsFalse();

        await Assert.That(BotLandRules.IsFarm(16)).IsTrue();
        await Assert.That(BotLandRules.IsHome(1)).IsTrue();
    }
}
