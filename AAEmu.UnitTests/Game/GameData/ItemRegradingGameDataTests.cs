using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.GameData;

public class ItemRegradingGameDataTests
{
    private const string Ratios = """
        CREATE TABLE item_enchant_ratios (item_enchant_ratio_group_id INTEGER, grade INTEGER, grade_enchant_success_ratio INTEGER,
            grade_enchant_great_success_ratio INTEGER, grade_enchant_break_ratio INTEGER, grade_enchant_downgrade_ratio INTEGER,
            grade_enchant_downgrade_min INTEGER, grade_enchant_downgrade_max INTEGER, grade_enchant_cost INTEGER);
        INSERT INTO item_enchant_ratios VALUES (1, 2, 5000, 500, 0, 0, NULL, NULL, 20), (1, 3, 4000, 400, 1000, 0, 0, 0, 30), (9, 2, 100, 0, 0, 0, 0, 0, 70);
        """;

    private const string Items = """
        CREATE TABLE item_enchant_ratio_items (item_enchant_ratio_group_id INTEGER, item_id INTEGER);
        INSERT INTO item_enchant_ratio_items VALUES (9, 777);
        """;

    [Test]
    public async Task GetItemEnchantRatio_OrdinaryItem_HasTheOddsOfItsGrade()
    {
        var gameData = Load(Ratios + Items);

        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(1, grade: 2)).GradeEnchantSuccessRatio).IsEqualTo(5000);
        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(1, grade: 3)).GradeEnchantBreakRatio).IsEqualTo(1000);
        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(1, grade: 11))).IsNull();
    }

    [Test]
    public async Task GetItemEnchantRatio_ItemOfAGroup_HasTheOddsOfThatGroup()
    {
        var gameData = Load(Ratios + Items);

        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(777, grade: 2)).GradeEnchantCost).IsEqualTo(70);
    }

    [Test]
    public async Task LoadEnchantRatios_WithoutGroups_StillHasTheOrdinaryOdds()
    {
        var gameData = Load(Ratios);

        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(777, grade: 2)).GradeEnchantCost).IsEqualTo(20);
    }

    [Test]
    public async Task LoadEnchantRatios_ColumnIsMissing_LeavesRegradingOff()
    {
        var gameData = Load("CREATE TABLE item_enchant_ratios (item_enchant_ratio_group_id INTEGER, grade INTEGER);");

        await Assert.That(gameData.GetItemEnchantRatio(ItemOf(1, grade: 2))).IsNull();
        await Assert.That(Load("").GetItemEnchantRatio(ItemOf(1, grade: 2))).IsNull();
    }

    private static Item ItemOf(uint templateId, byte grade) => new(1, new ItemTemplate { Id = templateId }, 1) { Grade = grade };

    private static ItemGameData Load(string tables)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = tables + "SELECT 1;";
            command.ExecuteNonQuery();
        }

        var gameData = new ItemGameData();
        gameData.LoadEnchantRatios(connection);
        return gameData;
    }
}
