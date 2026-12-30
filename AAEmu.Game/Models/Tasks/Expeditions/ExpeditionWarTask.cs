using AAEmu.Game.Core.Managers;

namespace AAEmu.Game.Models.Tasks.Expeditions;

/// <summary>
/// Ends guild wars when their time is over
/// </summary>
public class ExpeditionWarTask : Task
{
    public override void Execute()
    {
        ExpeditionWars.Instance.EndFinished(DateTime.UtcNow);
    }
}
