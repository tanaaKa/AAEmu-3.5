using AAEmu.Game.Models.Game.AI;

namespace AAEmu.UnitTests.Game.AI;

public sealed class ReturnStraightRulesTests
{
    [Test]
    public async Task BlinkMaxClimb_MatchesZonesAreaRules()
    {
        var blinkMaxClimbDegrees = ReturnStraightRules.BlinkMaxClimbDegrees;
        await Assert.That(blinkMaxClimbDegrees).IsEqualTo(45f);
    }
}