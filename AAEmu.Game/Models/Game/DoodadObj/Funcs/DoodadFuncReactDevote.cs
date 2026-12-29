using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// Counts the hits of a skill as donations. The quests of the Auroria bases fire that skill when they are completed.
/// </summary>
public class DoodadFuncReactDevote : DoodadPhaseFuncTemplate
{
    public uint SkillId { get; set; }
    /// <summary>Hits the next phase takes</summary>
    public int Count { get; set; }
    public int NextPhase { get; set; }

    public override bool Use(BaseUnit caster, Doodad owner) => false;

    /// <summary>
    /// Counts one hit and moves the object on when it was the last one
    /// </summary>
    internal void Hit(BaseUnit caster, Doodad owner)
    {
        if (DoodadFuncDevote.AddProgress(owner, Count) && NextPhase > 0)
            owner.SwitchPhase(caster, (uint)NextPhase);
    }
}
