using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Skills.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotReviverTests
{
    [Test]
    [Arguments(80, false, false, true)]
    [Arguments(80, true, false, false)]
    [Arguments(80, true, true, true)]
    [Arguments(5, false, true, true)]
    [Arguments(1, false, false, false)]
    [Arguments(0, false, true, false)]
    public async Task Accepts_OfferedHealth_TakesRealRevivesAndAlwaysThoseOfPlayers(int health, bool isLooping, bool fromPlayer, bool expected)
    {
        await Assert.That(BotReviver.Accepts(health, isLooping, fromPlayer)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, false, true)]
    [Arguments(true, true, false)]
    [Arguments(false, true, false)]
    public async Task IsRevive_Targets_OnlySkillsForTheDead(bool targetDead, bool targetAlive, bool expected)
    {
        await Assert.That(BotReviver.IsRevive(new SkillTemplate { TargetDead = targetDead, TargetAlive = targetAlive })).IsEqualTo(expected);
    }

    [Test]
    public async Task IsRevive_NoSkill_IsFalse()
    {
        await Assert.That(BotReviver.IsRevive(null)).IsFalse();
    }
}
