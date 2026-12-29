using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Crime;

namespace AAEmu.UnitTests.Game.Models.Game.Crime;

public class TrialRulesTests
{
    [Test]
    public async Task SeatOf_JurySeats_FiveForEachOfFourCourts()
    {
        await Assert.That(TrialManager.SeatOf(4937)).IsEqualTo((1u, 1));
        await Assert.That(TrialManager.SeatOf(4941)).IsEqualTo((1u, 5));
        await Assert.That(TrialManager.SeatOf(4942)).IsEqualTo((2u, 1));
        await Assert.That(TrialManager.SeatOf(4956)).IsEqualTo((4u, 5));
    }

    [Test]
    public async Task SeatOf_PewsAndOtherDoodads_NoJurySeat()
    {
        await Assert.That(TrialManager.SeatOf(5137)).IsEqualTo((1u, 0));
        await Assert.That(TrialManager.SeatOf(5140)).IsEqualTo((4u, 0));
        await Assert.That(TrialManager.SeatOf(4936)).IsEqualTo((0u, 0));
        await Assert.That(TrialManager.SeatOf(4957)).IsEqualTo((0u, 0));
    }

    [Test]
    public async Task LimitJailTime_TakesTheLowerLimitThatIsSet()
    {
        await Assert.That(TrialData.LimitJailTime(1320, 180, 0)).IsEqualTo(180);
        await Assert.That(TrialData.LimitJailTime(1320, 180, 30)).IsEqualTo(30);
        await Assert.That(TrialData.LimitJailTime(1320, 0, 0)).IsEqualTo(1320);
        await Assert.That(TrialData.LimitJailTime(12, 180, 30)).IsEqualTo(12);
    }
}
