using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// The end of a community center's cycle. The residents get their share and the development starts over.
/// </summary>
public class DoodadFuncResidentBalance : DoodadPhaseFuncTemplate
{
    public int NextPhase { get; set; }

    public override bool Use(BaseUnit caster, Doodad owner)
    {
        ResidentManager.Instance.PayOut(ZoneManager.Instance.GetZoneByKey(owner.Transform.ZoneId)?.GroupId ?? 0);
        if (NextPhase <= 0)
            return false;

        owner.OverridePhase = NextPhase;
        return true;
    }
}
