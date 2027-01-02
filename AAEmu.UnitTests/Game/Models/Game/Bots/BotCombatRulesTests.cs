using System.Numerics;
using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotCombatRulesTests
{
    [Test]
    public async Task PreferArea_EnoughEnemiesInReach_AreaFirst()
    {
        await Assert.That(BotCombatRules.PreferArea(2, 2)).IsTrue();
        await Assert.That(BotCombatRules.PreferArea(1, 2)).IsFalse();
    }

    [Test]
    public async Task PreferArea_SwitchedOff_NeverAreaFirst()
    {
        await Assert.That(BotCombatRules.PreferArea(5, 0)).IsFalse();
    }

    [Test]
    [Arguments(0f, 5f, 5f, true)]
    [Arguments(0f, 7f, 5f, false)]
    [Arguments(10f, 3f, 5f, true)]
    [Arguments(-4f, 0f, 5f, true)]
    [Arguments(26f, 0f, 5f, false)]
    public async Task HitsBystander_LineOfTwentyMeters_SeesWhatStandsNextToIt(float x, float y, float reach, bool expected)
    {
        await Assert.That(BotCombatRules.HitsBystander(new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f), reach, [new Vector3(x, y, 0f)])).IsEqualTo(expected);
    }

    [Test]
    public async Task HitsBystander_Circle_OnlySeesWhatIsInside()
    {
        var middle = new Vector3(10f, 10f, 0f);

        await Assert.That(BotCombatRules.HitsBystander(middle, middle, 6f, [new Vector3(15f, 10f, 0f)])).IsTrue();
        await Assert.That(BotCombatRules.HitsBystander(middle, middle, 4f, [new Vector3(15f, 10f, 0f)])).IsFalse();
        await Assert.That(BotCombatRules.HitsBystander(middle, middle, 4f, [])).IsFalse();
    }

    [Test]
    [Arguments(140, 0f, 100f, 700f)]
    [Arguments(1000, 0f, 100f, 1000f)]
    [Arguments(1000, 0f, 80f, 800f)]
    [Arguments(1000, 2000f, 100f, 2000f)]
    public async Task PauseAfter_AnySkill_IsNeverShorterThanAPlayers(int sharedCooldownMs, float castMs, float speedPercent, float expected)
    {
        await Assert.That(BotCombatRules.PauseAfter(sharedCooldownMs, castMs, speedPercent)).IsEqualTo(expected);
    }

    [Test]
    public async Task AttackRank_BuffsAndHeals_StayInFrontOfTheAttacks()
    {
        await Assert.That(BotCombatRules.AttackRank(BotSkillUse.SelfHeal, true, false, false, true)).IsEqualTo(0);
        await Assert.That(BotCombatRules.AttackRank(BotSkillUse.SelfBuff, true, true, true, true)).IsEqualTo(0);
    }

    [Test]
    public async Task AttackRank_Attacks_GoByChainThenCrowdThenCombo()
    {
        var chain = BotCombatRules.AttackRank(BotSkillUse.Attack, true, true, false, true);
        var crowd = BotCombatRules.AttackRank(BotSkillUse.AttackNear, true, false, false, true);
        var combo = BotCombatRules.AttackRank(BotSkillUse.Attack, true, false, true, true);
        var rest = BotCombatRules.AttackRank(BotSkillUse.Attack, true, false, false, true);

        await Assert.That(chain).IsLessThan(crowd);
        await Assert.That(crowd).IsLessThan(combo);
        await Assert.That(combo).IsLessThan(rest);
    }

    [Test]
    public async Task AttackRank_PlainAttackOfATree_NeverComesBeforeSomethingWithACooldown()
    {
        var plain = BotCombatRules.AttackRank(BotSkillUse.Attack, false, true, true, false);

        await Assert.That(plain).IsEqualTo(BotCombatRules.AttackRank(BotSkillUse.Attack, true, false, false, false));
    }

    [Test]
    [Arguments(BotSkillUse.AttackNear, 7000, false, false)]
    [Arguments(BotSkillUse.AttackNear, 7000, true, true)]
    [Arguments(BotSkillUse.AttackGround, 5000, false, true)]
    [Arguments(BotSkillUse.Attack, 6500, false, true)]
    public async Task IsWorthStanding_LongAreaCast_NeedsACrowd(BotSkillUse use, int castMs, bool preferArea, bool expected)
    {
        await Assert.That(BotCombatRules.IsWorthStanding(use, castMs, preferArea)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, false, false)]
    [Arguments(true, true, true)]
    [Arguments(false, false, true)]
    [Arguments(false, true, true)]
    public async Task SuitsEnemy_SkillForPlayersOnly_IsNotUsedOnMonsters(bool playersOnly, bool enemyIsPlayer, bool expected)
    {
        await Assert.That(BotCombatRules.SuitsEnemy(playersOnly, enemyIsPlayer)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0f, 4f)]
    [Arguments(3f, 4f)]
    [Arguments(10f, 9f)]
    public async Task AreaReach_Radius_LeavesAMeterToSpare(float radius, float expected)
    {
        await Assert.That(BotCombatRules.AreaReach(radius)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(BotStyle.Melee, false, 15f, true)]
    [Arguments(BotStyle.Melee, true, 15f, false)]
    [Arguments(BotStyle.Archer, false, 15f, false)]
    [Arguments(BotStyle.Archer, false, 3f, true)]
    public async Task MayLeap_ByStyle_OnlyMeleeGoesToAFarEnemy(BotStyle style, bool keepsAway, float distance, bool expected)
    {
        await Assert.That(BotCombatRules.MayLeap(style, keepsAway, distance, 3f)).IsEqualTo(expected);
    }

    [Test]
    public async Task PullScore_LoneMobFurtherAway_BeatsNearGroup()
    {
        var lone = BotCombatRules.PullScore(30f, 0, 20f);
        var grouped = BotCombatRules.PullScore(15f, 1, 20f);

        await Assert.That(lone).IsLessThan(grouped);
    }

    [Test]
    public async Task TooManyAdds_AloneAndCrowded_LeavesIt()
    {
        await Assert.That(BotCombatRules.TooManyAdds(3, 2, false)).IsTrue();
        await Assert.That(BotCombatRules.TooManyAdds(2, 2, false)).IsFalse();
    }

    [Test]
    public async Task TooManyAdds_InParty_TakesIt()
    {
        await Assert.That(BotCombatRules.TooManyAdds(5, 2, true)).IsFalse();
    }

    [Test]
    public async Task PullStep_NoAddsOrNoRangedSkill_FightsAsUsual()
    {
        await Assert.That(BotCombatRules.PullStep(0, false, 20f, 3f, 25f)).IsEqualTo(BotPullStep.None);
        await Assert.That(BotCombatRules.PullStep(2, false, 20f, 3f, 5f)).IsEqualTo(BotPullStep.None);
    }

    [Test]
    public async Task PullStep_TargetNotFightingYet_Approaches()
    {
        await Assert.That(BotCombatRules.PullStep(1, false, 30f, 3f, 25f)).IsEqualTo(BotPullStep.Approach);
    }

    [Test]
    public async Task PullStep_TargetOnItsWay_Holds()
    {
        await Assert.That(BotCombatRules.PullStep(1, true, 15f, 3f, 25f)).IsEqualTo(BotPullStep.Hold);
    }

    [Test]
    public async Task PullStep_TargetArrived_FightsAsUsual()
    {
        await Assert.That(BotCombatRules.PullStep(1, true, 3.5f, 3f, 25f)).IsEqualTo(BotPullStep.None);
    }

    [Test]
    public async Task WantsPotion_OnlyInAFightThatGoesBadly()
    {
        await Assert.That(BotConsumables.WantsPotion(true, true, 20, 35)).IsTrue();
        await Assert.That(BotConsumables.WantsPotion(true, false, 20, 35)).IsFalse();
        await Assert.That(BotConsumables.WantsPotion(true, true, 50, 35)).IsFalse();
        await Assert.That(BotConsumables.WantsPotion(false, true, 20, 35)).IsFalse();
    }

    [Test]
    public async Task WantsMeal_OnlyBetweenFightsAndNotTwice()
    {
        await Assert.That(BotConsumables.WantsMeal(true, false, 40, 60, false)).IsTrue();
        await Assert.That(BotConsumables.WantsMeal(true, true, 40, 60, false)).IsFalse();
        await Assert.That(BotConsumables.WantsMeal(true, false, 40, 60, true)).IsFalse();
        await Assert.That(BotConsumables.WantsMeal(true, false, 80, 60, false)).IsFalse();
    }

    [Test]
    public async Task BuyCount_EnoughMoney_FillsTheStock()
    {
        await Assert.That(BotConsumables.BuyCount(4, 10, 10000, 50, 20)).IsEqualTo(6);
    }

    [Test]
    public async Task BuyCount_LittleMoney_BuysWhatTheShareAllows()
    {
        await Assert.That(BotConsumables.BuyCount(0, 10, 1000, 50, 20)).IsEqualTo(4);
    }

    [Test]
    public async Task BuyCount_StockedOrFreeOrBroke_BuysNothing()
    {
        await Assert.That(BotConsumables.BuyCount(10, 10, 10000, 50, 20)).IsEqualTo(0);
        await Assert.That(BotConsumables.BuyCount(0, 10, 10000, 0, 20)).IsEqualTo(0);
        await Assert.That(BotConsumables.BuyCount(0, 10, 0, 50, 20)).IsEqualTo(0);
    }

    [Test]
    public async Task KindOf_InstantEffectsWinOverSlowOnes()
    {
        await Assert.That(BotConsumables.KindOf(true, false, true, false)).IsEqualTo(BotConsumableKind.HealthPotion);
        await Assert.That(BotConsumables.KindOf(false, true, false, true)).IsEqualTo(BotConsumableKind.ManaPotion);
        await Assert.That(BotConsumables.KindOf(false, false, true, true)).IsEqualTo(BotConsumableKind.Food);
        await Assert.That(BotConsumables.KindOf(false, false, false, true)).IsEqualTo(BotConsumableKind.Drink);
        await Assert.That(BotConsumables.KindOf(false, false, false, false)).IsEqualTo(BotConsumableKind.None);
    }

    [Test]
    public async Task PickStrength_DishesOfSeveralLevels_TakesTheBestThatFits()
    {
        await Assert.That(BotConsumables.PickStrength([10, 40, 20, 50], 45)).IsEqualTo(1);
        await Assert.That(BotConsumables.PickStrength([30, 20, 50], 5)).IsEqualTo(1);
        await Assert.That(BotConsumables.PickStrength([50, 10], 12)).IsEqualTo(1);
        await Assert.That(BotConsumables.PickStrength([], 12)).IsEqualTo(-1);
        await Assert.That(BotConsumables.StrengthOf(50, 0)).IsEqualTo(50);
    }
}
