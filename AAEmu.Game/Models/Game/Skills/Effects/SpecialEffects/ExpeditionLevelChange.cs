using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

public class ExpeditionLevelChange : SpecialEffectAction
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
        if (caster is not Character character)
            return;

        if (character.Expedition == null || character.Expedition.OwnerId != character.Id)
        {
            // The ribbon is kept
            skill.Cancelled = true;
            character.SendErrorMessage(ErrorMessageType.OnlyExpeditionOwner);
        }
        else if (!character.Expedition.RaiseLevel((uint)value1, false))
        {
            skill.Cancelled = true;
            character.SendMessage("This ribbon is for another guild level.");
        }
    }
}
