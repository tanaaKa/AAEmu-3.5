using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotJusticeRulesTests
{
    [Test]
    public async Task IsThief_NobodyOrEverybody_FollowsThePercent()
    {
        await Assert.That(BotJusticeRules.IsThief("Zelona", 0, 0)).IsFalse();
        await Assert.That(BotJusticeRules.IsThief("Zelona", 100, 0)).IsTrue();
    }

    [Test]
    public async Task IsThief_AlreadyWanted_StopsStealing()
    {
        await Assert.That(BotJusticeRules.IsThief("Zelona", 100, CrimeManager.WantedCrimePointThreshold - 1)).IsTrue();
        await Assert.That(BotJusticeRules.IsThief("Zelona", 100, CrimeManager.WantedCrimePointThreshold)).IsFalse();
    }

    [Test]
    public async Task MaySteal_FromAnotherBot_Yes()
    {
        await Assert.That(BotJusticeRules.MaySteal(true, true, 7, 3, true, false)).IsTrue();
    }

    [Test]
    public async Task MaySteal_FromAPlayerOrSomeoneOffline_OnlyWhenPlayersMayBeRobbed()
    {
        await Assert.That(BotJusticeRules.MaySteal(true, true, 7, 3, false, false)).IsFalse();
        await Assert.That(BotJusticeRules.MaySteal(true, true, 7, 3, null, false)).IsFalse();
        await Assert.That(BotJusticeRules.MaySteal(true, true, 7, 3, false, true)).IsTrue();
    }

    [Test]
    public async Task MaySteal_NotAThiefOrItsOwnPlant_No()
    {
        await Assert.That(BotJusticeRules.MaySteal(false, true, 7, 3, true, true)).IsFalse();
        await Assert.That(BotJusticeRules.MaySteal(true, true, 3, 3, true, true)).IsFalse();
        await Assert.That(BotJusticeRules.MaySteal(true, false, 7, 3, true, true)).IsFalse();
    }
}
