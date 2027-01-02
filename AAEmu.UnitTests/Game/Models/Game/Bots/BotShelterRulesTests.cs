using System.Numerics;
using AAEmu.Game.Models.Game.Bots;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotShelterRulesTests
{
    [Test]
    [Arguments(100_000, 12_000, true)]
    [Arguments(24_000, 12_000, true)]
    [Arguments(15_000, 12_000, false)]
    [Arguments(0, 12_000, false)]
    [Arguments(0, 0, false)]
    public async Task IsDeadly_FixedDamage_ComparesWithHealth(int fixedDamage, int maxHealth, bool expected)
    {
        await Assert.That(BotShelterRules.IsDeadly(fixedDamage, maxHealth)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(5f, 100f, 8000, 5.4f, false)]
    [Arguments(5f, 20f, 3000, 5.4f, true)]
    [Arguments(25f, 20f, 0, 5.4f, true)]
    public async Task CanOutrun_ReachAndCastTime_ComparesWithTheWay(float distance, float reach, int castMs, float speed, bool expected)
    {
        await Assert.That(BotShelterRules.CanOutrun(distance, reach, castMs, speed)).IsEqualTo(expected);
    }

    [Test]
    public async Task PlaceInside_Outside_OnItsOwnSideWellInside()
    {
        var place = BotShelterRules.PlaceInside(new Vector3(120f, 100f, 21f), new Vector3(100f, 100f, 20f), 5f);

        await Assert.That(place).IsNotNull();
        await Assert.That(place!.Value.X).IsGreaterThan(100f);
        await Assert.That(Vector3.Distance(place.Value, new Vector3(100f, 100f, 20f))).IsLessThan(2.5f);
    }

    [Test]
    public async Task PlaceInside_DeepInside_Stays()
    {
        await Assert.That(BotShelterRules.PlaceInside(new Vector3(102f, 100f, 20f), new Vector3(100f, 100f, 20f), 5f)).IsNull();
        await Assert.That(BotShelterRules.PlaceInside(new Vector3(100f, 100f, 20f), new Vector3(100f, 100f, 20f), 5f)).IsNull();
    }
}
