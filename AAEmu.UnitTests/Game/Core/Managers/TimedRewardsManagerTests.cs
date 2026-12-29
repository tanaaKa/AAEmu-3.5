using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class TimedRewardsManagerTests
{
    [Test]
    [Arguments(59, true, false)] // A short disconnect keeps the time already waited
    [Arguments(60, true, true)]
    [Arguments(600, true, true)]
    [Arguments(600, false, false)] // Bots get no credits
    public async Task RestartsCreditWait_OnlyAfterABreak(int minutesSinceTick, bool isPremium, bool expected)
    {
        var credits = new CurrencyValuesConfig { TickAmountPremium = 50, TickMinutes = 60 };
        var now = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

        await Assert.That(TimedRewardsManager.RestartsCreditWait(now.AddMinutes(-minutesSinceTick), now, credits, isPremium)).IsEqualTo(expected);
    }
}
