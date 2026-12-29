using AAEmu.Commons.Utils;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

/// <summary>
/// Rewards of the Login Tracker. A month lists them by the number of logins and some numbers have a bonus on top.
/// </summary>
[GameData]
public class AttendanceGameData : Singleton<AttendanceGameData>, IGameDataLoader
{
    private ILookup<(int Year, int Month), (int Number, AttendanceReward Reward)> _rewards =
        Array.Empty<(int Year, int Month, int Number, AttendanceReward Reward)>().ToLookup(row => (row.Year, row.Month), row => (row.Number, row.Reward));

    /// <summary>
    /// What an account gets for its login number so and so of a month. The data ends some day, then the same month of the last known year counts.
    /// </summary>
    public List<AttendanceReward> GetRewards(int year, int month, int number)
    {
        if (!_rewards.Contains((year, month)))
            year = _rewards.Where(rows => rows.Key.Month == month && rows.Key.Year < year).Select(rows => rows.Key.Year).DefaultIfEmpty().Max();

        return _rewards[(year, month)].Where(row => row.Number == number).Select(row => row.Reward).ToList();
    }

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        var rows = new List<(int Year, int Month, int Number, AttendanceReward Reward)>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT year, month, day_count, item_id, item_count FROM account_attendance_rewards
            WHERE item_id > 0 AND item_count > 0 ORDER BY additional_reward, id
            """;
        using var sqliteReader = command.ExecuteReader();
        using var reader = new SQLiteWrapperReader(sqliteReader);
        while (reader.Read())
        {
            rows.Add((reader.GetInt32("year"), reader.GetInt32("month"), reader.GetInt32("day_count"),
                new AttendanceReward(reader.GetUInt32("item_id"), reader.GetInt32("item_count"))));
        }

        _rewards = rows.ToLookup(row => (row.Year, row.Month), row => (row.Number, row.Reward));
    }

    public void PostLoad()
    {
    }
}
