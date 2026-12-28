using AAEmu.Game.GameData;

namespace AAEmu.Game.Models.Game.Expeditions;

/// <summary>
/// Level and experience of a guild
/// </summary>
public sealed class ExpeditionProgress
{
    private readonly Lock _lock = new();
    private bool _isChanged;

    public uint Level { get; private set; } = 1;
    public uint Exp { get; private set; }
    public uint DailyExp { get; private set; }
    public DateTime UpdatedAt { get; private set; } = DateTime.UnixEpoch;

    /// <summary>
    /// Experience of that day, 0 when the last one came earlier
    /// </summary>
    public uint DailyExpOn(DateTime now) => UpdatedAt.Date == now.Date ? DailyExp : 0;

    public void Restore(uint level, uint exp, uint dailyExp, DateTime updatedAt)
    {
        lock (_lock)
            (Level, Exp, DailyExp, UpdatedAt) = (Math.Max(1, level), exp, dailyExp, updatedAt);
    }

    /// <summary>
    /// Adds experience up to the limit of the day and up to what the highest level needs
    /// </summary>
    /// <returns>How much was added</returns>
    public uint AddExp(int amount, DateTime now, IReadOnlyList<ExpeditionLevel> levels)
    {
        if (amount <= 0 || levels.Count == 0)
            return 0;

        lock (_lock)
        {
            if (UpdatedAt.Date != now.Date)
                DailyExp = 0;

            var added = Math.Min((uint)amount, levels[^1].TotalExp - Math.Min(Exp, levels[^1].TotalExp));
            var dailyLimit = levels.FirstOrDefault(row => row.Level == Level).DailyExp;
            if (dailyLimit > 0)
                added = Math.Min(added, dailyLimit - Math.Min(DailyExp, dailyLimit));
            if (added == 0)
                return 0;

            Exp += added;
            DailyExp += added;
            UpdatedAt = now;
            _isChanged = true;
            return added;
        }
    }

    /// <summary>
    /// Goes up to the next level
    /// </summary>
    /// <param name="next">Has to be the level after the current one</param>
    /// <param name="isExpNeeded">False for items that raise the level without the experience, the guild then gets the missing part</param>
    public bool TryRaise(ExpeditionLevel next, bool isExpNeeded)
    {
        lock (_lock)
        {
            if (next.Level != Level + 1 || (isExpNeeded && Exp < next.TotalExp))
                return false;

            Level = next.Level;
            Exp = Math.Max(Exp, next.TotalExp);
            _isChanged = true;
            return true;
        }
    }

    /// <summary>
    /// The values to save, null when nothing changed since the last call
    /// </summary>
    internal (uint Level, uint Exp, uint DailyExp, DateTime UpdatedAt)? TakeChange()
    {
        lock (_lock)
        {
            if (!_isChanged)
                return null;
            _isChanged = false;
            return (Level, Exp, DailyExp, UpdatedAt);
        }
    }
}
