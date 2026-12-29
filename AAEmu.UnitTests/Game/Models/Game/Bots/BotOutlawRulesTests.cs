using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotOutlawRulesTests
{
    [Test]
    public async Task IsOutlaw_NobodyOrEverybody_FollowsThePercent()
    {
        await Assert.That(BotOutlawRules.IsOutlaw("Zelona", 0)).IsFalse();
        await Assert.That(BotOutlawRules.IsOutlaw("Zelona", 100)).IsTrue();
    }

    [Test]
    public async Task IsHunter_AnOutlaw_Never()
    {
        await Assert.That(BotOutlawRules.IsHunter("Zelona", 100, 100)).IsFalse();
        await Assert.That(BotOutlawRules.IsHunter("Zelona", 100, 0)).IsTrue();
        await Assert.That(BotOutlawRules.IsHunter("Zelona", 0, 0)).IsFalse();
    }

    [Test]
    public async Task IsVictim_ABotOfAboutTheSameLevelInAContestedZone_Yes()
    {
        await Assert.That(BotOutlawRules.IsVictim(true, false, 0, 5, false, BotPvpZone.Conflict, false)).IsTrue();
        await Assert.That(BotOutlawRules.IsVictim(true, false, -5, 5, false, BotPvpZone.Building, false)).IsTrue();
    }

    [Test]
    public async Task IsVictim_APlayer_OnlyWhenPlayersMayBeAttacked()
    {
        await Assert.That(BotOutlawRules.IsVictim(false, false, 0, 5, false, BotPvpZone.Conflict, false)).IsFalse();
        await Assert.That(BotOutlawRules.IsVictim(false, true, 0, 5, false, BotPvpZone.Conflict, false)).IsTrue();
    }

    [Test]
    public async Task IsVictim_ProtectedPeacefulWantedOrFarFromItsLevel_No()
    {
        await Assert.That(BotOutlawRules.IsVictim(true, false, 0, 5, false, BotPvpZone.Conflict, true)).IsFalse();
        await Assert.That(BotOutlawRules.IsVictim(true, false, 0, 5, false, BotPvpZone.Peace, false)).IsFalse();
        await Assert.That(BotOutlawRules.IsVictim(true, false, 0, 5, true, BotPvpZone.Conflict, false)).IsFalse();
        await Assert.That(BotOutlawRules.IsVictim(true, false, 2, 5, false, BotPvpZone.Conflict, false)).IsFalse();
        await Assert.That(BotOutlawRules.IsVictim(true, false, -6, 5, false, BotPvpZone.Conflict, false)).IsFalse();
    }

    [Test]
    public async Task IsQuarry_OnlyTheWantedAndPlayersOnlyWhenAllowed()
    {
        await Assert.That(BotOutlawRules.IsQuarry(true, true, false, 5, 5)).IsTrue();
        await Assert.That(BotOutlawRules.IsQuarry(false, true, true, 0, 5)).IsFalse();
        await Assert.That(BotOutlawRules.IsQuarry(true, false, false, 0, 5)).IsFalse();
        await Assert.That(BotOutlawRules.IsQuarry(true, false, true, 0, 5)).IsTrue();
        await Assert.That(BotOutlawRules.IsQuarry(true, true, false, 6, 5)).IsFalse();
    }
}
