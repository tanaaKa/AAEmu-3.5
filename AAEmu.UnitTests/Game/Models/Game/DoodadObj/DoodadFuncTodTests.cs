using AAEmu.Game.Models.Game.DoodadObj.Funcs;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

public class DoodadFuncTodTests
{
    /// <summary>
    /// The day begins at 6 and leads to the night at 18, which leads back to the day
    /// </summary>
    [Test]
    [Arguments(3f, false)]
    [Arguments(6f, true)]
    [Arguments(12f, true)]
    [Arguments(18f, false)]
    [Arguments(23f, false)]
    public async Task IsDue_TwoPhasesThatLeadToEachOther_ExactlyOneIsRight(float now, bool isDay)
    {
        await Assert.That(DoodadFuncTod.IsDue(now, 6f, 18f)).IsEqualTo(isDay);
        await Assert.That(DoodadFuncTod.IsDue(now, 18f, 6f)).IsEqualTo(!isDay);
    }

    [Test]
    [Arguments(11f, false)]
    [Arguments(12f, true)]
    [Arguments(23f, true)]
    public async Task IsDue_NoWayBack_WaitsForItsTime(float now, bool expected)
    {
        await Assert.That(DoodadFuncTod.IsDue(now, 12f, null)).IsEqualTo(expected);
    }
}
