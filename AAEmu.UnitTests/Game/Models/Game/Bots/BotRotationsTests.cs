using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotRotationsTests
{
    private static BotWorth? Worth(BotSkillUse use, BotStyle style, bool roleTree = true, bool fillerTree = false, float range = 20f, BotWorth worth = BotWorth.Core) =>
        BotRotations.WorthOf(new BotSkillRule("Some Skill", use, Worth: worth), style, roleTree, fillerTree, range);

    [Test]
    public async Task WorthOf_PlainAttack_IsLearnedInOneTreeOnly()
    {
        await Assert.That(Worth(BotSkillUse.Attack, BotStyle.Mage, fillerTree: true, worth: BotWorth.Filler)).IsEqualTo(BotWorth.Core);
        await Assert.That(Worth(BotSkillUse.Attack, BotStyle.Mage, fillerTree: false, worth: BotWorth.Filler)).IsNull();
    }

    [Test]
    public async Task WorthOf_AvoidedSkill_IsNeverLearned()
    {
        await Assert.That(Worth(BotSkillUse.Avoid, BotStyle.Melee)).IsNull();
    }

    [Test]
    [Arguments(BotSkillUse.Attack, 4f)]
    [Arguments(BotSkillUse.CloseIn, 20f)]
    public async Task WorthOf_MeleeSkill_IsOnlyForMelee(BotSkillUse use, float range)
    {
        await Assert.That(Worth(use, BotStyle.Archer, range: range)).IsNull();
        await Assert.That(Worth(use, BotStyle.Mage, range: range)).IsNull();
        await Assert.That(Worth(use, BotStyle.Melee, range: range)).IsEqualTo(BotWorth.Core);
        await Assert.That(Worth(use, BotStyle.Tank, range: range)).IsEqualTo(BotWorth.Core);
    }

    [Test]
    public async Task WorthOf_StrikeAroundTheBot_HelpsAnArcherLess()
    {
        await Assert.That(Worth(BotSkillUse.AttackNear, BotStyle.Archer, roleTree: false)).IsEqualTo(BotWorth.Good);
        await Assert.That(Worth(BotSkillUse.AttackNear, BotStyle.Archer, roleTree: false, worth: BotWorth.Good)).IsEqualTo(BotWorth.Nice);
        await Assert.That(Worth(BotSkillUse.AttackNear, BotStyle.Mage, roleTree: true)).IsEqualTo(BotWorth.Core);
        await Assert.That(Worth(BotSkillUse.AttackNear, BotStyle.Tank, roleTree: false)).IsEqualTo(BotWorth.Core);
    }

    [Test]
    public async Task WorthOf_HealerAttacksOfOtherTrees_ComeAfterItsHeals()
    {
        await Assert.That(Worth(BotSkillUse.Attack, BotStyle.Healer, roleTree: false)).IsEqualTo(BotWorth.Good);
        await Assert.That(Worth(BotSkillUse.SelfHeal, BotStyle.Healer, roleTree: false)).IsEqualTo(BotWorth.Core);
        await Assert.That(Worth(BotSkillUse.Attack, BotStyle.Healer, roleTree: true)).IsEqualTo(BotWorth.Core);
    }

    [Test]
    public async Task PassiveRule_UnlistedPassive_IsForEverybody()
    {
        var rule = BotRotations.PassiveRule("Some Passive From A Later Patch");

        await Assert.That(rule.Worth).IsEqualTo(BotWorth.Good);
        await Assert.That(rule.For).IsEqualTo(BotStyle.Anybody);
    }

    [Test]
    public async Task PassiveRule_ShieldPassive_IsNothingForArchers()
    {
        var rule = BotRotations.PassiveRule("shield edge");

        await Assert.That((rule.For & BotStyle.Tank) != 0).IsTrue();
        await Assert.That((rule.For & BotStyle.Archer) != 0).IsFalse();
    }

    [Test]
    public async Task Rules_SkillsThatBuildAWall_AreNotUsedOnMonsters()
    {
        await Assert.That(BotRotations.TryFind("Boneyard", out var boneyard)).IsTrue();
        await Assert.That(boneyard.PlayersOnly).IsTrue();
        await Assert.That(BotRotations.TryFind("Imprison", out var imprison)).IsTrue();
        await Assert.That(imprison.Use).IsEqualTo(BotSkillUse.Avoid);
    }

    [Test]
    public async Task Rules_EveryAttackThatHitsAPlace_IsAnAttack()
    {
        foreach (var use in Enum.GetValues<BotSkillUse>())
        {
            if (BotRotations.IsArea(use))
                await Assert.That(BotRotations.IsAttack(use)).IsTrue();
        }

        await Assert.That(BotRotations.IsAttack(BotSkillUse.Song)).IsFalse();
        await Assert.That(BotRotations.IsAttack(BotSkillUse.Taunt)).IsFalse();
    }

    [Test]
    public async Task Rules_EveryTreeWithAPlainAttack_HasOne()
    {
        await Assert.That(BotRotations.Rules.Count(rule => rule.Worth == BotWorth.Filler)).IsGreaterThanOrEqualTo(5);
        await Assert.That(BotRotations.Rules.Where(rule => rule.Worth == BotWorth.Filler).All(rule => rule.Use is BotSkillUse.Attack or BotSkillUse.SelfHeal)).IsTrue();
    }
}
