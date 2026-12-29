using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// Switches all objects of another kind, such as the merchant that comes with a developed community center
/// </summary>
public class DoodadFuncChangeOtherDoodadPhase : DoodadPhaseFuncTemplate
{
    public uint TargetDoodadId { get; set; }
    public int TargetPhase { get; set; }
    public int NextPhase { get; set; }

    public override bool Use(BaseUnit caster, Doodad owner)
    {
        if (TargetDoodadId > 0 && TargetPhase > 0)
            DonationObjects.Instance.Switch(caster, owner, TargetDoodadId, (uint)TargetPhase);

        if (NextPhase <= 0)
            return false;

        owner.OverridePhase = NextPhase;
        return true;
    }
}
