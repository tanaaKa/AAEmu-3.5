using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

public class AddExpeditionContributionPoint : SpecialEffectAction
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

        if (character.Expedition is not { } expedition || expedition.AwardContributionPoint(character.Id, value1) is not { } member)
        {
            // The item is kept
            skill.Cancelled = true;
            character.SendErrorMessage(ErrorMessageType.OnlyExpeditionMember);
            return;
        }

        expedition.SendPacket(new SCExpeditionMemberStatusChangedPacket(member, 0));
        character.SendGamePointChange(GamePointKind.Contribution, value1);
    }
}
