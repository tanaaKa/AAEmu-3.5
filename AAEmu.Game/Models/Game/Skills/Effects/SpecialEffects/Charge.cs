using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills.Buffs;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

/// <summary>
/// SpecialEffect linked with adding charges to a buff.
/// </summary>
public class Charge : SpecialEffectAction
{
    protected override SpecialType SpecialEffectActionType => SpecialType.Charge;

    public override void Execute(BaseUnit caster, SkillCaster casterObj, BaseUnit target, SkillCastTarget targetObj,
        CastAction castObj,
        Skill skill, SkillObject skillObject, DateTime time, int buffId, int minCharge, int maxCharge, int unused)
    {
        if (caster is Character) { Logger.Debug("Special effects: Charge buffId {0}, minCharge {1}, maxCharge {2}, unused {3}", buffId, minCharge, maxCharge, unused); }

        var template = SkillManager.Instance.GetBuffTemplate((uint)buffId);
        if (target is not Unit || template == null)
            return;

        // The skill data already names the unit that holds the charge, for Mettle that is the caster itself
        var charge = Random.Shared.Next(minCharge, maxCharge);
        if (template.StackRule != BuffStackRule.ChargeExtend)
            charge += target.Buffs.GetEffectFromBuffId((uint)buffId)?.Charge ?? 0;

        target.Buffs.AddBuff(new Buff(target, caster, casterObj, template, skill, time)
        {
            Charge = Math.Min(charge, template.MaxCharge)
        });
    }
}
