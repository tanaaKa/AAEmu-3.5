using System.Numerics;
using AAEmu.Game.Models.Game.Skills.Plots.Tree;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.UnitTests.Game.Models.Game.World;

public class AreaShapeTests
{
    private static BaseUnit At(float x, float y, float z = 0f)
    {
        var unit = new BaseUnit { ObjId = 1 };
        unit.Transform.Local.SetPosition(x, y, z);
        return unit;
    }

    private static async Task<bool> Hits(AreaShape shape, Vector3 to, BaseUnit unit)
    {
        await Task.CompletedTask;
        return shape.ComputeLine(Vector3.Zero, to, [unit]).Count == 1;
    }

    [Test]
    [Arguments(10f, 0f, 0f, true)]
    [Arguments(10f, 2.9f, 0f, true)]
    [Arguments(10f, 3.1f, 0f, false)]
    [Arguments(24f, 0f, 0f, true)]
    [Arguments(29f, 0f, 0f, false)]
    [Arguments(-4f, 0f, 0f, false)]
    [Arguments(10f, 0f, 4f, false)]
    public async Task ComputeLine_FixedLength_ReachesPastTheTarget(float x, float y, float z, bool expected)
    {
        var shape = new AreaShape { Type = AreaShapeType.Line, Value1 = 3f, Value2 = 25f, Value3 = 3f };

        await Assert.That(await Hits(shape, new Vector3(12f, 0f, 0f), At(x, y, z))).IsEqualTo(expected);
    }

    [Test]
    [Arguments(11f, true)]
    [Arguments(15f, false)]
    public async Task ComputeLine_AsLongAsTheWay_EndsAtTheTarget(float x, bool expected)
    {
        var shape = new AreaShape { Type = AreaShapeType.Line, Value1 = 2f, CalcDistance = true };

        await Assert.That(await Hits(shape, new Vector3(12f, 0f, 0f), At(x, 0f))).IsEqualTo(expected);
    }

    [Test]
    public async Task ComputeLine_Slope_FollowsTheGround()
    {
        var shape = new AreaShape { Type = AreaShapeType.Line, Value1 = 2f, Value2 = 20f, Value3 = 2f };

        await Assert.That(await Hits(shape, new Vector3(10f, 0f, 10f), At(18f, 0f, 18f))).IsTrue();
        await Assert.That(await Hits(shape, new Vector3(10f, 0f, 10f), At(18f, 0f, 0f))).IsFalse();
    }

    [Test]
    public async Task RandomDistance_ManySpots_FillTheWholeArea()
    {
        var spots = Enumerable.Range(0, 4000).Select(_ => PlotTargetInfo.RandomDistance(7.5f)).ToList();

        await Assert.That(spots.Max()).IsLessThanOrEqualTo(7.5f);
        await Assert.That(spots.Min()).IsLessThan(1f);
        // Half of the area lies within seven tenths of its radius
        await Assert.That(spots.Count(spot => spot < 7.5f * MathF.Sqrt(0.5f))).IsBetween(1800, 2200);
    }
}
