using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.World.Interactions;

public class SummonDoodad : IWorldInteraction
{
    public void Execute(BaseUnit caster, SkillCaster casterType, BaseUnit target, SkillCastTarget targetType,
        uint skillId, uint doodadId, DoodadFuncTemplate objectFunc = null)
    {
        var doodad = DoodadManager.Instance.Create(caster.ParentWorld, 0, doodadId, caster, true);
        if (doodad == null)
        {
            return;
        }
        doodad.Transform = target.Transform.CloneDetached(doodad);
        doodad.FuncGroupId = Doodad.FindSummonGroup(doodad.Template.FuncGroups,
            id => DoodadManager.Instance.GetFuncsForGroup(id)?.Count > 0 || DoodadManager.Instance.GetPhaseFunc(id)?.Count > 0);
        doodad.InitDoodad();
        doodad.Spawn();
    }
}
