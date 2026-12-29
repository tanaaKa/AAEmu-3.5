using AAEmu.Game.GameData;

namespace AAEmu.Game.Models.Game.Char;

/// <summary>State of a merit quest in the numbers of the client</summary>
public enum TodayAssignmentState : byte
{
    Locked = 0,
    Ready = 1,
    Progress = 2,
    Done = 3
}

/// <summary>What the client asks for with a click on a merit quest</summary>
public enum TodayAssignmentRequest : byte
{
    Unlock = 1,
    Accept = 2
}

public static class TodayAssignmentRules
{
    /// <summary>
    /// Sender of the reward letter. The client has the texts of this letter itself.
    /// </summary>
    public const string RewardMailSender = ".todayAssignment";

    /// <summary>
    /// The rewards for exactly this many merit quests. The levels share rows and the row with the lowest fitting limit counts.
    /// </summary>
    public static IEnumerable<TodayQuestReward> RewardsFor(IReadOnlyList<TodayQuestReward> rewards, int level, int completed)
    {
        var fitting = rewards.Where(reward => reward.MaxLevel >= level).ToList();
        if (fitting.Count == 0)
            return [];

        var limit = fitting.Min(reward => reward.MaxLevel);
        return fitting.Where(reward => reward.MaxLevel == limit && reward.Goal == completed && reward.ItemId != 0 && reward.ItemCount > 0);
    }

    /// <summary>
    /// Picks one of the quests that a character may get. Every quest is as likely as the others.
    /// </summary>
    /// <param name="step">Step that is unlocked</param>
    /// <param name="fits">Whether the character meets the requirements of a group</param>
    /// <param name="free">Whether the character can start a quest</param>
    /// <param name="next">Random number below the given one</param>
    /// <returns>The group and its quest, or null when there is none</returns>
    public static (uint Group, uint Quest)? Pick(TodayQuestStep step, Func<TodayQuestGroup, bool> fits, Func<uint, bool> free, Func<int, int> next)
    {
        var quests = step.Groups.Where(fits).SelectMany(group => group.Quests.Where(free).Select(quest => (group.Id, quest))).ToList();
        return quests.Count == 0 ? null : quests[next(quests.Count)];
    }
}
