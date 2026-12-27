using AAEmu.Game.Physics.Static;

namespace AAEmu.UnitTests.Game.Physics.Static;

/// <summary>Constants ported from ArcheageZones <c>WalkerCollision</c> stuck-tail rules.</summary>
public sealed class WalkerStuckRulesTests
{
    [Test]
    public async Task StuckTiming_MatchesZoneNative_Traces()
    {
        var stuckEndMs = WalkerCollision.StuckEndMs;
        await Assert.That(stuckEndMs).IsEqualTo(1_200);
        var stuckSpeed = WalkerCollision.StuckSpeed;
        await Assert.That(stuckSpeed).IsEqualTo(0.15f);
    }
}