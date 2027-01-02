using System.Numerics;
using AAEmu.Game.Models.Game.Trading;

namespace AAEmu.UnitTests.Game.Models.Game.Trading;

public class PackRaidRulesTests
{
    private static readonly DateTime s_now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    [Test]
    [Arguments(1, 8)]
    [Arguments(20, 16)]
    [Arguments(30, 27)]
    [Arguments(55, 33)]
    public async Task BandFor_CarrierLevel_TakesTheClosestBandits(int level, int expected)
    {
        await Assert.That(PackRaidRules.BandFor(level).Level).IsEqualTo(expected);
    }

    [Test]
    public async Task Between_Roll_StaysBetweenTheBounds()
    {
        await Assert.That(PackRaidRules.Between(250, 700, 0)).IsEqualTo(250);
        await Assert.That(PackRaidRules.Between(250, 700, 1)).IsEqualTo(700);
        await Assert.That(PackRaidRules.Between(250, 100, 0.5)).IsEqualTo(250);
    }

    [Test]
    public async Task Travelled_Teleport_DoesNotCount()
    {
        await Assert.That(PackRaidRules.Travelled(12f, 1)).IsEqualTo(12);
        await Assert.That(PackRaidRules.Travelled(900f, 1)).IsEqualTo(0);
        await Assert.That(PackRaidRules.Travelled(12f, 0)).IsEqualTo(0);
    }

    [Test]
    public async Task GroupSize_MorePeopleAndPacks_BringMoreRaiders()
    {
        var config = new PackRaidConfig();

        await Assert.That(PackRaidRules.GroupSize(1, 1, config)).IsEqualTo(2);
        await Assert.That(PackRaidRules.GroupSize(1, 2, config)).IsEqualTo(4);
        await Assert.That(PackRaidRules.GroupSize(5, 1, config)).IsEqualTo(4);
        await Assert.That(PackRaidRules.GroupSize(100, 50, config)).IsEqualTo(config.MaxRaiders);
    }

    [Test]
    public async Task FleetSize_MorePacks_BringMoreShipsUpToTheLimit()
    {
        var config = new PackRaidConfig();

        await Assert.That(PackRaidRules.FleetSize(1, config)).IsEqualTo(1);
        await Assert.That(PackRaidRules.FleetSize(7, config)).IsEqualTo(2);
        await Assert.That(PackRaidRules.FleetSize(200, config)).IsEqualTo(config.MaxShips);
    }

    [Test]
    public async Task SpeedBonus_FastCarrier_IsLimited()
    {
        await Assert.That(PackRaidRules.SpeedBonus(0f, 5f, 13f)).IsEqualTo(0);
        await Assert.That(PackRaidRules.SpeedBonus(30f, 6.5f, 13f)).IsEqualTo(1000);
    }

    [Test]
    public async Task Places_FirstPlace_IsAheadOfTheCarrier()
    {
        var first = PackRaidRules.Places(new Vector2(100, 100), new Vector2(3, 0), 40f).First();

        await Assert.That(first.X).IsEqualTo(140f);
        await Assert.That(first.Y).IsEqualTo(100f);
    }

    [Test]
    public async Task PlaceInGroup_EveryRaider_HasItsOwnPlace()
    {
        var places = Enumerable.Range(0, 14).Select(i => PackRaidRules.PlaceInGroup(Vector2.Zero, i, 2.5f)).ToList();

        foreach (var place in places)
            await Assert.That(places.Count(other => Vector2.Distance(place, other) < 1f)).IsEqualTo(1);
    }

    [Test]
    [Arguments(new ulong[] { 1 }, new ulong[] { 1 }, false)]
    [Arguments(new ulong[] { 1 }, new ulong[] { 2 }, true)]
    [Arguments(new ulong[] { 1, 2, 3 }, new ulong[] { 3 }, false)]
    [Arguments(new ulong[] { 1 }, new ulong[] { 1, 2 }, false)]
    [Arguments(new ulong[] { 1 }, new ulong[] { 1, 2, 3 }, true)]
    [Arguments(new ulong[] { 1 }, new ulong[0], false)]
    public async Task IsNewTrip_OnlyWhenMostPacksAreNew(ulong[] known, ulong[] packs, bool expected)
    {
        await Assert.That(PackRaidRules.IsNewTrip(known.ToHashSet(), packs.ToHashSet())).IsEqualTo(expected);
    }

    [Test]
    public async Task PackKey_SameNumberButMadeLater_IsAnotherPack()
    {
        await Assert.That(PackRaidRules.PackKey(7, s_now)).IsEqualTo(PackRaidRules.PackKey(7, s_now));
        await Assert.That(PackRaidRules.PackKey(7, s_now)).IsNotEqualTo(PackRaidRules.PackKey(7, s_now.AddSeconds(1)));
        await Assert.That(PackRaidRules.PackKey(7, s_now)).IsNotEqualTo(PackRaidRules.PackKey(8, s_now));
    }

    [Test]
    public async Task IsStolen_OnlyAfterTheTimeAndWhenTurnedOn()
    {
        await Assert.That(PackRaidRules.IsStolen(s_now.AddSeconds(-44), s_now, 45)).IsFalse();
        await Assert.That(PackRaidRules.IsStolen(s_now.AddSeconds(-45), s_now, 45)).IsTrue();
        await Assert.That(PackRaidRules.IsStolen(s_now.AddHours(-1), s_now, 0)).IsFalse();
    }
}
