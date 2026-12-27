using AAEmu.Game.Models.Game.AI;

namespace AAEmu.UnitTests.Game.AI;

public sealed class ReturnMovementRulesTests
{
    [Test]
    public async Task ReturnWaypointArrival_MatchesChaseAdvanceScale()
    {
        var returnWaypointArrivalMetres = ReturnMovementRules.ReturnWaypointArrivalMetres;
        await Assert.That(returnWaypointArrivalMetres).IsEqualTo(0.8f);
        var returnPlanRetries = ReturnMovementRules.ReturnPlanRetries;
        await Assert.That(returnPlanRetries).IsEqualTo(3);
        var returnTimeoutMs = ReturnMovementRules.ReturnTimeoutMs;
        await Assert.That(returnTimeoutMs).IsEqualTo(20_000);
        await Assert.That(ReturnMovementRules.TeleportHomeHeightEnabled).IsTrue();
        await Assert.That(ReturnMovementRules.TeleportEndsWalkEnabled).IsTrue();
        await Assert.That(ReturnMovementRules.ReturnKeepsNewHostiles).IsTrue();
    }
}