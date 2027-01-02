using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.World.Zones;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Core.Managers.World;

public class ZonePeaceTests
{
    [Test]
    [Arguments(ZoneConflictType.Peace, false, true)]
    [Arguments(ZoneConflictType.Peace, true, false)]
    [Arguments(ZoneConflictType.War, false, false)]
    [Arguments(ZoneConflictType.Conflict, false, false)]
    [Arguments(ZoneConflictType.Tension, false, false)]
    public async Task IsAtPeace_StateOfTheConflict_OnlyCountsPeace(ZoneConflictType state, bool closed, bool expected)
    {
        await Assert.That(ZoneManager.IsAtPeace(new ConflictInState(state) { Closed = closed })).IsEqualTo(expected);
    }

    [Test]
    public async Task IsAtPeace_ZoneWithoutConflict_IsFalse()
    {
        await Assert.That(ZoneManager.IsAtPeace((ZoneConflict)null)).IsFalse();
    }

    [Test]
    [Arguments(FactionsEnum.PeaceZone, ZoneConflictType.War, true)]
    [Arguments(FactionsEnum.NuiaAlliance, ZoneConflictType.War, false)]
    [Arguments(FactionsEnum.Invalid, ZoneConflictType.Peace, true)]
    [Arguments(FactionsEnum.Invalid, ZoneConflictType.Conflict, false)]
    public async Task IsAtPeace_FactionOfTheZone_PeaceZonesAlwaysCount(FactionsEnum faction, ZoneConflictType state, bool expected)
    {
        await Assert.That(ZoneManager.IsAtPeace(new Zone { FactionId = faction }, new ConflictInState(state))).IsEqualTo(expected);
    }

    [Test]
    public async Task Describe_TimeOfPeace_NamesZoneAndMinutesLeft()
    {
        await Assert.That(ZonePeaceNotice.Describe("Ynystere", TimeSpan.FromSeconds(61))).IsEqualTo("Ynystere is at peace for another 2 minutes, players cannot fight there.");
        await Assert.That(ZonePeaceNotice.Describe("Ynystere", TimeSpan.FromSeconds(-5))).Contains("another 1 minutes");
        await Assert.That(ZonePeaceNotice.Describe(null, null)).IsEqualTo("This zone is a peace zone, players cannot fight there.");
    }

    private sealed class ConflictInState : ZoneConflict
    {
        public ConflictInState(ZoneConflictType state) : base(null)
        {
            CurrentZoneState = state;
        }
    }
}
