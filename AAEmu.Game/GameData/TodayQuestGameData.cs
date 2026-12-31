using AAEmu.Commons.Utils;
using AAEmu.Game.GameData.Framework;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Utils.DB;

using Microsoft.Data.Sqlite;

namespace AAEmu.Game.GameData;

public enum TodayQuestKind : byte
{
    Merit,
    Guild,
    Family
}

/// <param name="Id">Id of the step, the server names it in its packets</param>
/// <param name="RealStep">Number of the step in the window, the client names it in its packets</param>
/// <param name="ItemId">Item that unlocks the step for a day, 0 for none</param>
/// <param name="ItemCount">How many of them</param>
/// <param name="OrUnitReqs">Whether one of the requirements is enough</param>
/// <param name="Groups">Groups of quests that the step takes its quest from</param>
/// <param name="Kind">Whether it is a merit quest or a mission of the guild or family</param>
/// <param name="MinGroupLevel">Lowest level of the guild or family</param>
/// <param name="MaxGroupLevel">Highest level of the guild or family</param>
public sealed record TodayQuestStep(uint Id, uint RealStep, uint ItemId, int ItemCount, bool OrUnitReqs, IReadOnlyList<TodayQuestGroup> Groups,
    TodayQuestKind Kind = TodayQuestKind.Merit, uint MinGroupLevel = 0, uint MaxGroupLevel = 0)
{
    public bool CostsItem => ItemId != 0 && ItemCount > 0;
}

/// <param name="Id">Id of the group</param>
/// <param name="OrUnitReqs">Whether one of the requirements is enough</param>
/// <param name="Quests">Quests of the group</param>
/// <param name="MinGuildLevel">Lowest level of the guild</param>
/// <param name="MaxGuildLevel">Highest level of the guild, 0 for any</param>
/// <param name="IsRepeating">Whether the mission can be accepted again on the same day after it is done</param>
public sealed record TodayQuestGroup(uint Id, bool OrUnitReqs, IReadOnlyList<uint> Quests, uint MinGuildLevel = 0, uint MaxGuildLevel = 0, bool IsRepeating = false);

/// <param name="MaxLevel">Highest character level that gets this reward</param>
/// <param name="Goal">How many merit quests of a day it takes</param>
/// <param name="ItemId">The reward</param>
/// <param name="ItemCount">How many of it</param>
public readonly record struct TodayQuestReward(int MaxLevel, int Goal, uint ItemId, int ItemCount);

/// <summary>
/// Merit quests of the Daily Schedule window and the daily missions of guilds and families
/// </summary>
[GameData]
public class TodayQuestGameData : Singleton<TodayQuestGameData>, IGameDataLoader
{
    public IReadOnlyList<TodayQuestStep> Steps { get; internal set; } = [];
    public IReadOnlyList<TodayQuestReward> Rewards { get; internal set; } = [];

    public TodayQuestStep GetStep(uint id) => Steps.FirstOrDefault(step => step.Id == id);

    public TodayQuestStep GetByRealStep(uint realStep) => Steps.FirstOrDefault(step => step.RealStep == realStep);

    /// <summary>Whether a quest is a merit quest or a mission of a guild or family</summary>
    public bool IsMeritQuest(uint questId) => Steps.Any(step => step.Groups.Any(group => group.Quests.Contains(questId)));

    /// <summary>
    /// What a character of this level gets for its merit quest number so and so of the day
    /// </summary>
    public IEnumerable<TodayQuestReward> GetRewards(int level, int completed) => TodayAssignmentRules.RewardsFor(Rewards, level, completed);

    public void Load(SqliteConnection connection, SqliteConnection connection2)
    {
        var quests = Read(connection, "SELECT today_quest_group_id, quest_context_id FROM today_quest_group_quests",
            reader => (Group: reader.GetUInt32("today_quest_group_id"), Quest: reader.GetUInt32("quest_context_id"))).ToLookup(row => row.Group, row => row.Quest);
        var groups = Read(connection, "SELECT id, step_id, or_unit_reqs, expedition_level_min, expedition_level_max, automatic_restart FROM today_quest_groups ORDER BY id",
            reader => (Step: reader.GetUInt32("step_id"), Id: reader.GetUInt32("id"), Or: reader.GetBoolean("or_unit_reqs"),
                Min: reader.GetUInt32("expedition_level_min", 0), Max: reader.GetUInt32("expedition_level_max", 0), Repeating: reader.GetBoolean("automatic_restart")))
            .ToLookup(row => row.Step, row => new TodayQuestGroup(row.Id, row.Or, quests[row.Id].Distinct().ToList(), row.Min, row.Max, row.Repeating));
        Steps = Read(connection, """
            SELECT id, real_step, item_id, item_num, or_unit_reqs, expedition_only, family_only,
                   expedition_level_min, expedition_level_max, family_level_min, family_level_max
            FROM today_quest_steps ORDER BY real_step
            """, reader =>
        {
            var kind = reader.GetBoolean("expedition_only") ? TodayQuestKind.Guild : reader.GetBoolean("family_only") ? TodayQuestKind.Family : TodayQuestKind.Merit;
            var level = kind == TodayQuestKind.Family ? "family_level" : "expedition_level";
            return new TodayQuestStep(reader.GetUInt32("id"), reader.GetUInt32("real_step"), reader.GetUInt32("item_id", 0), reader.GetInt32("item_num", 0),
                reader.GetBoolean("or_unit_reqs"), groups[reader.GetUInt32("id")].ToList(), kind,
                kind == TodayQuestKind.Merit ? 0 : reader.GetUInt32(level + "_min", 0), kind == TodayQuestKind.Merit ? 0 : reader.GetUInt32(level + "_max", 0));
        });
        Rewards = Read(connection, """
            SELECT g.level, i.goal, i.item_id, i.item_num FROM today_quest_goals g
            LEFT JOIN today_quest_goal_items i ON i.today_quest_goal_id = g.id
            """, reader => new TodayQuestReward(reader.GetInt32("level"), reader.GetInt32("goal", 0), reader.GetUInt32("item_id", 0), reader.GetInt32("item_num", 0)));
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
