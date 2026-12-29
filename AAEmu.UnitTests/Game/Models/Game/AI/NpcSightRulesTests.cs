using System.Numerics;
using AAEmu.Game.Models.Game.AI;

namespace AAEmu.UnitTests.Game.Models.Game.AI;

public class NpcSightRulesTests
{
    private static bool Nothing(Vector3 from, Vector3 to) => false;

    private static bool Everything(Vector3 from, Vector3 to) => true;

    [Test]
    public async Task IsClear_FloorBetween_IsNotClear()
    {
        await Assert.That(NpcSightRules.IsClear(new Vector3(0, 0, 13), Vector3.Zero, Nothing, Everything)).IsFalse();
    }

    [Test]
    public async Task IsClear_SameFloor_DoesNotAskForFloors()
    {
        await Assert.That(NpcSightRules.IsClear(new Vector3(8, 0, 1), Vector3.Zero, Nothing, Everything)).IsTrue();
    }

    [Test]
    public async Task IsClear_WallBetween_IsNotClear()
    {
        await Assert.That(NpcSightRules.IsClear(new Vector3(8, 0, 0), Vector3.Zero, Everything, Nothing)).IsFalse();
    }

    [Test]
    public async Task IsClear_LowObstacle_IsSeenOver()
    {
        await Assert.That(NpcSightRules.IsClear(new Vector3(8, 0, 0), Vector3.Zero, (from, _) => from.Z < 1f, Nothing)).IsTrue();
    }

    [Test]
    public async Task IsClear_RightNextToEachOther_IsAlwaysClear()
    {
        await Assert.That(NpcSightRules.IsClear(new Vector3(1, 0, 0), Vector3.Zero, Everything, Everything)).IsTrue();
    }

    [Test]
    [Arguments(12.8f, 6f, false)]
    [Arguments(-12.8f, 6f, false)]
    [Arguments(4f, 1f, true)]
    [Arguments(12.8f, 20f, true)]
    public async Task IsInHeight_Gap_CountsLikeADistance(float gap, float range, bool expected)
    {
        await Assert.That(NpcSightRules.IsInHeight(gap, range, 1.1f)).IsEqualTo(expected);
    }
}
