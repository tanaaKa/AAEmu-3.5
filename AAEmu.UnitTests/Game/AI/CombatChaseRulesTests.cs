using AAEmu.Game.Models.Game.AI;

namespace AAEmu.UnitTests.Game.AI;

public sealed class CombatChaseRulesTests
{
    [Test]
    public async Task ChaseReplanTiming_MatchesZones()
    {
        var chaseReplanMs = CombatChaseRules.ChaseReplanMs;
        await Assert.That(chaseReplanMs).IsEqualTo(500);
        var chaseReplanMetres = CombatChaseRules.ChaseReplanMetres;
        await Assert.That(chaseReplanMetres).IsEqualTo(1.5f);
    }

    [Test]
    public async Task ChaseWaypointArrival_AlignsWithReturnRoute()
    {
        var chaseWaypointArrivalMetres = CombatChaseRules.ChaseWaypointArrivalMetres;
        await Assert.That(chaseWaypointArrivalMetres)
            .IsEqualTo(ReturnMovementRules.ReturnWaypointArrivalMetres);
    }
}