using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;

namespace AAEmu.Game.Models.Tasks.Quests;

/// <summary>
/// Opens the new day of the Login Tracker for players who are online at midnight
/// </summary>
public class AttendanceNewDayTask : Task
{
    public override void Execute()
    {
        foreach (var character in WorldManager.Instance.GetAllCharacters())
            AttendanceManager.Instance.SendCalendar(character, DateTime.UtcNow);
    }
}
