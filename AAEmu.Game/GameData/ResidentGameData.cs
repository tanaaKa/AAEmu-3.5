using AAEmu.Commons.Utils;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

/// <summary>
/// The community centers and the kinds of buildings that make their owner a resident
/// </summary>
[GameData]
public class ResidentGameData : Singleton<ResidentGameData>, IGameDataLoader
{
    private Dictionary<uint, uint> _workbenches = [];
    private HashSet<uint> _houseCategories = [];

    /// <summary>The workbench of each community center by the zone group</summary>
    public IReadOnlyDictionary<uint, uint> Workbenches => _workbenches;

    /// <summary>Whether owning a building of this category makes a resident</summary>
    public bool QualifiesForResidency(uint categoryId) => _houseCategories.Contains(categoryId);

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        var workbenches = new Dictionary<uint, uint>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT zone_group_id, doodad_almighty_id FROM local_developments ORDER BY id";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
                workbenches.TryAdd(reader.GetUInt32("zone_group_id"), reader.GetUInt32("doodad_almighty_id"));
        }

        var houseCategories = new HashSet<uint>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT * FROM resident_conditions";
            using var reader = new SQLiteWrapperReader(command.ExecuteReader());
            while (reader.Read())
                houseCategories.Add(reader.GetUInt32("category_id"));
        }

        _workbenches = workbenches;
        _houseCategories = houseCategories;
    }

    public void PostLoad()
    {
    }
}
