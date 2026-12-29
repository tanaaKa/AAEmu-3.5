using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

public class ResidentServicePoint : SpecialEffectAction
{
    public override void Execute(BaseUnit caster,
        SkillCaster casterObj,
        BaseUnit target,
        SkillCastTarget targetObj,
        CastAction castObj,
        Skill skill,
        SkillObject skillObject,
        DateTime time,
        int value1,
        int value2,
        int value3,
        int value4)
    {
        if (caster is not Character character || skill == null)
            return;

        // The points belong to the donated token, some skills take it by themselves and others leave that to the object
        if (ResidentManager.Instance.TakeDonation(character.Id, skill.Template.Id) || SkillManager.Instance.GetSkillReagentsBySkillId(skill.Template.Id).Count > 0)
            ResidentManager.Instance.AddPoints(character, value1);
    }
}
