using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.ItemEnchants;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

using NLog;

namespace AAEmu.Game.GameData;

public partial class ItemGameData
{
    /// <summary>The odds of every item that no other group names</summary>
    private const int OrdinaryEnchantRatioGroup = 1;

    private static readonly string[] s_enchantRatioColumns =
    [
        "item_enchant_ratio_group_id", "grade", "grade_enchant_success_ratio", "grade_enchant_great_success_ratio", "grade_enchant_break_ratio",
        "grade_enchant_downgrade_ratio", "grade_enchant_downgrade_min", "grade_enchant_downgrade_max", "grade_enchant_cost"
    ];

    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private readonly Dictionary<(int Group, int Grade), ItemEnchantRatio> _enchantRatios = [];
    private readonly Dictionary<uint, int> _enchantRatioGroups = [];

    /// <summary>
    /// Loads the odds and the price of regrading, which had a place in the item grades before 3.0
    /// </summary>
    internal void LoadEnchantRatios(SqliteConnection connection)
    {
        _enchantRatios.Clear();
        _enchantRatioGroups.Clear();

        var missing = s_enchantRatioColumns.Except(ColumnsOf(connection, "item_enchant_ratios")).ToList();
        if (missing.Count > 0)
        {
            Logger.Warn($"Items cannot be regraded, the table item_enchant_ratios has no {string.Join(", ", missing)}");
            return;
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM item_enchant_ratios";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader(), true);
            while (reader.Read())
            {
                var ratio = new ItemEnchantRatio
                {
                    ItemEnchantRatioGroupId = reader.GetInt32("item_enchant_ratio_group_id"),
                    Grade = reader.GetInt32("grade"),
                    GradeEnchantSuccessRatio = reader.GetInt32("grade_enchant_success_ratio"),
                    GradeEnchantGreatSuccessRatio = reader.GetInt32("grade_enchant_great_success_ratio"),
                    GradeEnchantBreakRatio = reader.GetInt32("grade_enchant_break_ratio"),
                    GradeEnchantDowngradeRatio = reader.GetInt32("grade_enchant_downgrade_ratio"),
                    GradeEnchantDowngradeMin = reader.GetInt32("grade_enchant_downgrade_min"),
                    GradeEnchantDowngradeMax = reader.GetInt32("grade_enchant_downgrade_max"),
                    GradeEnchantCost = reader.GetInt32("grade_enchant_cost")
                };
                _enchantRatios[(ratio.ItemEnchantRatioGroupId, ratio.Grade)] = ratio;
            }
        }

        if (!new[] { "item_enchant_ratio_group_id", "item_id" }.Except(ColumnsOf(connection, "item_enchant_ratio_items")).Any())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT item_id, item_enchant_ratio_group_id FROM item_enchant_ratio_items";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader(), true);
            while (reader.Read())
                _enchantRatioGroups[reader.GetUInt32("item_id")] = reader.GetInt32("item_enchant_ratio_group_id");
        }

        Logger.Info($"Loaded {_enchantRatios.Count} regrade odds, {_enchantRatioGroups.Count} items have odds of their own");
    }

    /// <summary>
    /// The odds and the price of regrading an item as it is now
    /// </summary>
    /// <returns>Null when the game data has none</returns>
    public ItemEnchantRatio GetItemEnchantRatio(Item item)
    {
        return _enchantRatios.GetValueOrDefault((_enchantRatioGroups.GetValueOrDefault(item.TemplateId, OrdinaryEnchantRatioGroup), item.Grade));
    }

    private static HashSet<string> ColumnsOf(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_table_info(@table)";
        command.Parameters.AddWithValue("@table", table);
        using var reader = command.ExecuteReader();
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
            columns.Add(reader.GetString(0));
        return columns;
    }
}
