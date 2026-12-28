using AAEmu.Commons.Utils;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

/// <param name="Level">Level of the guild</param>
/// <param name="TotalExp">Experience that the guild needs for this level</param>
/// <param name="DailyExp">Most experience that a guild of this level gets per day, 0 for no limit</param>
/// <param name="BuffId">Buff of the members, 0 for none</param>
/// <param name="ItemId">Ribbon that the leader hands in for this level, 0 for none</param>
/// <param name="ItemCount">How many ribbons</param>
public readonly record struct ExpeditionLevel(uint Level, uint TotalExp, uint DailyExp, uint BuffId, uint ItemId, int ItemCount);

/// <param name="Level">Level of the family</param>
/// <param name="Exp">Experience that the family needs for this level</param>
/// <param name="BuffId">Buff of the members</param>
public readonly record struct FamilyLevel(uint Level, uint Exp, uint BuffId);

/// <summary>
/// Levels of guilds and families
/// </summary>
[GameData]
public class GroupLevelGameData : Singleton<GroupLevelGameData>, IGameDataLoader
{
    public IReadOnlyList<ExpeditionLevel> ExpeditionLevels { get; internal set; } = [];
    public IReadOnlyList<FamilyLevel> FamilyLevels { get; internal set; } = [];

    public ExpeditionLevel? GetExpeditionLevel(uint level)
    {
        foreach (var row in ExpeditionLevels)
            if (row.Level == level)
                return row;
        return null;
    }

    /// <summary>
    /// The highest family level that this much experience is enough for
    /// </summary>
    public FamilyLevel GetFamilyLevel(uint exp) => FamilyLevels.LastOrDefault(row => row.Exp <= exp);

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        ExpeditionLevels = Read(connection, """
            SELECT l.id, l.total_exp, l.daily_exp, b.buff_id, r.item_id, r.amount FROM expedition_levels l
            LEFT JOIN expedition_level_buffs b ON b.expedition_level_id = l.id
            LEFT JOIN expedition_level_reqs r ON r.expedition_level_id = l.id
            ORDER BY l.id
            """, reader => new ExpeditionLevel(reader.GetUInt32("id"), reader.GetUInt32("total_exp"), reader.GetUInt32("daily_exp"),
            reader.GetUInt32("buff_id", 0), reader.GetUInt32("item_id", 0), reader.GetInt32("amount", 0)));
        FamilyLevels = Read(connection, "SELECT level, exp, buff_id FROM family_levels ORDER BY exp",
            reader => new FamilyLevel(reader.GetUInt32("level"), reader.GetUInt32("exp"), reader.GetUInt32("buff_id", 0)));
    }

    public void PostLoad()
    {
    }

    private static List<T> Read<T>(SqliteConnection connection, string query, Func<SQLiteWrapperReader, T> read)
    {
        var rows = new List<T>();
        using var command = connection.CreateCommand();
        command.CommandText = query;
        using var sqliteReader = command.ExecuteReader();
        using var reader = new SQLiteWrapperReader(sqliteReader);
        while (reader.Read())
            rows.Add(read(reader));
        return rows;
    }
}
