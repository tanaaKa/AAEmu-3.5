using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Models.Tasks.Expeditions;

/// <summary>
/// Takes a called guild member to the caller when the client did not start the skill for it
/// </summary>
public class ExpeditionSummonTask(Character character) : Task
{
    public override void Execute()
    {
        ExpeditionSummons.Instance.CompleteWithoutCast(character);
    }
}
