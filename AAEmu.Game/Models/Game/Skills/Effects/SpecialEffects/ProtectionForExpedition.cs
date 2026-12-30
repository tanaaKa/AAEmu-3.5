using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

public class ProtectionForExpedition : SpecialEffectAction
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

        if (!ExpeditionWars.Enabled || character.Expedition == null || character.Expedition.OwnerId != character.Id || character.Expedition.War != null)
        {
            // The treaty is kept
            skill.Cancelled = true;
            character.SendErrorMessage(character.Expedition?.War != null ? ErrorMessageType.ExpeditionBadStatus : ErrorMessageType.OnlyExpeditionOwner);
            return;
        }

        ExpeditionWars.Instance.Protect(character.Expedition, DateTime.UtcNow);
    }
}
