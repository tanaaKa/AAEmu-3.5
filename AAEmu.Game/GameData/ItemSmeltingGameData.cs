using AAEmu.Commons.Utils;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

/// <summary>
/// What can be refined, what it costs and what can come out of it
/// </summary>
[GameData]
public class ItemSmeltingGameData : Singleton<ItemSmeltingGameData>, IGameDataLoader
{
    private List<SmeltingRecipe> _recipes = [];

    /// <summary>
    /// The recipe for an item. The one that asks for the most proficiency the character has counts.
    /// </summary>
    public SmeltingRecipe Find(uint itemId, uint skillId, int proficiency)
    {
        return _recipes
            .Where(recipe => recipe.ItemId == itemId && (recipe.SkillId == 0 || recipe.SkillId == skillId) && recipe.Proficiency <= proficiency)
            .MaxBy(recipe => recipe.Proficiency);
    }

    /// <summary>Whether the item can be refined with this skill at any proficiency</summary>
    public bool Exists(uint itemId, uint skillId) => Find(itemId, skillId, int.MaxValue) != null;

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        var results = new List<(uint Recipe, SmeltingResult Result)>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM item_smelting_items ORDER BY id";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
            {
                results.Add((reader.GetUInt32("item_smelting_id"),
                    new SmeltingResult(reader.GetUInt32("item_id"), reader.GetByte("item_grade_id", 0), reader.GetInt32("display_prob"))));
            }
        }

        var costs = new List<(uint Set, SmeltingCost Cost)>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM item_set_items WHERE item_set_id IN (SELECT item_set_id FROM item_smeltings) ORDER BY id";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
                costs.Add((reader.GetUInt32("item_set_id"), new SmeltingCost(reader.GetUInt32("item_id"), reader.GetInt32("count"))));
        }

        var recipes = new List<SmeltingRecipe>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM item_smeltings ORDER BY id";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
            {
                var id = reader.GetUInt32("id");
                var set = reader.GetUInt32("item_set_id", 0);
                recipes.Add(new SmeltingRecipe(reader.GetUInt32("item_id"), reader.GetUInt32("skill_id", 0), reader.GetInt32("amount"),
                    reader.GetInt32("gold", 0), reader.GetInt32("actability_limit", 0),
                    costs.Where(row => row.Set == set).Select(row => row.Cost).ToList(),
                    results.Where(row => row.Recipe == id).Select(row => row.Result).ToList()));
            }
        }

        _recipes = recipes;
    }

    public void PostLoad()
    {
    }
}
