using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.Units.Movements;

namespace AAEmu.UnitTests.Game.Models.Game.Units;

public class MateFightSkillTests
{
    [Test]
    [Arguments(SkillTargetType.Hostile, SkillTargetRelation.Any, 6000, "Attack")]
    [Arguments(SkillTargetType.Hostile, SkillTargetRelation.Any, 0, "None")]
    [Arguments(SkillTargetType.Self, SkillTargetRelation.Hostile, 24000, "Around")]
    [Arguments(SkillTargetType.Self, SkillTargetRelation.Any, 18000, "Strengthen")]
    [Arguments(SkillTargetType.Self, SkillTargetRelation.Any, 3000, "None")]
    [Arguments(SkillTargetType.PetOwner, SkillTargetRelation.Any, 90000, "None")]
    public async Task Classify_TargetAndCooldown_DecideTheUse(SkillTargetType target, SkillTargetRelation relation, int cooldown, string expected)
    {
        var template = new SkillTemplate { TargetType = target, TargetRelation = relation, CooldownTime = cooldown };

        await Assert.That(Mate.Classify(template).ToString()).IsEqualTo(expected);
    }

    [Test]
    public async Task Classify_SkillThatHeals_IsHeal()
    {
        var template = new SkillTemplate { TargetType = SkillTargetType.Self, TargetRelation = SkillTargetRelation.Friendly, CooldownTime = 6000 };
        template.Effects.Add(new SkillEffect { Template = new HealEffect() });

        await Assert.That(Mate.Classify(template)).IsEqualTo(Mate.FightSkillKind.Heal);
    }

    [Test]
    public async Task GetMoveTime_AfterMoveOfTheClient_GoesOnWithItsClock()
    {
        var mate = new Mate { Template = new NpcTemplate() };
        mate.NoteClientMove(new UnitMoveType { Time = 123_456_789 });

        var time = mate.GetMoveTime(DateTime.UtcNow.AddMilliseconds(200));

        await Assert.That(time).IsBetween(123_456_989u, 123_457_989u);
    }
}
