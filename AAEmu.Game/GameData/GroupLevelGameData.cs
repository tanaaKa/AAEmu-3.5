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
/// <param name="MemberLimit">Most members of a guild of this level</param>
/// <param name="SummonLimit">Most members that one Guild Flare calls</param>
public readonly record struct ExpeditionLevel(uint Level, uint TotalExp, uint DailyExp, uint BuffId, uint ItemId, int ItemCount, int MemberLimit = 100, int SummonLimit = 10);

/// <param name="Level">Level of the family</param>
/// <param name="Exp">Experience that the family needs for this level</param>
/// <param name="BuffId">Buff of the members</param>
public readonly record struct FamilyLevel(uint Level, uint Exp, uint BuffId);

/// <param name="Count">Size of the family after this step</param>
/// <param name="ItemId">Item that the step costs</param>
/// <param name="ItemCount">How many of it</param>
public readonly record struct FamilyMemberLimit(int Count, uint ItemId, int ItemCount);

/// <summary>
/// Levels of guilds and families
/// </summary>
[GameData]
public class GroupLevelGameData : Singleton<GroupLevelGameData>, IGameDataLoader
{
    public IReadOnlyList<ExpeditionLevel> ExpeditionLevels { get; internal set; } = [];
    public IReadOnlyList<FamilyLevel> FamilyLevels { get; internal set; } = [];
    public IReadOnlyList<FamilyMemberLimit> FamilyMemberLimits { get; internal set; } = [];

    /// <summary>How many members of a family may have a role, by the number of the role</summary>
    public IReadOnlyDictionary<byte, int> FamilyRoles { get; internal set; } = new Dictionary<byte, int>();

    private Dictionary<uint, long> _settings = [];

    /// <summary>
    /// A value of the table content_configs. The table has only numbers, so the meanings come from comparing them with the texts of the client.
    /// </summary>
    public long GetSetting(uint id, long fallback) => _settings.TryGetValue(id, out var value) ? value : fallback;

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
            SELECT l.id, l.total_exp, l.daily_exp, l.member_limit, l.summon_limit, b.buff_id, r.item_id, r.amount FROM expedition_levels l
            LEFT JOIN expedition_level_buffs b ON b.expedition_level_id = l.id
            LEFT JOIN expedition_level_reqs r ON r.expedition_level_id = l.id
            ORDER BY l.id
            """, reader => new ExpeditionLevel(reader.GetUInt32("id"), reader.GetUInt32("total_exp"), reader.GetUInt32("daily_exp"),
            reader.GetUInt32("buff_id", 0), reader.GetUInt32("item_id", 0), reader.GetInt32("amount", 0),
            reader.GetInt32("member_limit", 100), reader.GetInt32("summon_limit", 10)));
        FamilyLevels = Read(connection, "SELECT level, exp, buff_id FROM family_levels ORDER BY exp",
            reader => new FamilyLevel(reader.GetUInt32("level"), reader.GetUInt32("exp"), reader.GetUInt32("buff_id", 0)));
        FamilyMemberLimits = Read(connection, "SELECT count, item_id, item_count FROM family_member_limits ORDER BY count",
            reader => new FamilyMemberLimit(reader.GetInt32("count"), reader.GetUInt32("item_id"), reader.GetInt32("item_count")));
        FamilyRoles = Read(connection, "SELECT id, role_count FROM family_roles",
            reader => (Id: (byte)reader.GetUInt32("id"), Count: reader.GetInt32("role_count"))).ToDictionary(row => row.Id, row => row.Count);
        _settings = Read(connection, "SELECT id, value FROM content_configs",
            reader => (Id: reader.GetUInt32("id"), Value: Convert.ToInt64(reader.GetInt32("value")))).ToDictionary(row => row.Id, row => row.Value);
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
