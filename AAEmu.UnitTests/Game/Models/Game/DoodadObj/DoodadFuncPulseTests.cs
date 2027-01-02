using System.Reflection;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

/// <summary>
/// The gate of Howling Abyss opens when a pack lies on each of its three plates
/// </summary>
[NotInParallel]
public class DoodadFuncPulseTests
{
    private const uint Plate = 5758;
    private const uint Lever = 5599;
    private const uint Gate = 5127;
    private const uint Empty = 14757;
    private const uint Pressed = 14758;
    private const uint Pulled = 14000;

    private readonly FieldInfo _singleton = typeof(Singleton<DoodadManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _previous;

    [Before(Test)]
    public void SetUp()
    {
        var doodads = new DoodadManager(
            Mock.Of<IObjectIdManager>().Object,
            Mock.Of<IDoodadIdManager>().Object,
            Mock.Of<IItemManager>().Object,
            new Lazy<IHousingManager>(() => Mock.Of<IHousingManager>().Object),
            Mock.Of<ISusManager>().Object);
        SetField(doodads, "_funcsByGroups", new Dictionary<uint, List<DoodadFunc>>());
        SetField(doodads, "_phaseFuncs", new Dictionary<uint, List<DoodadPhaseFunc>>
        {
            [Empty] = [Func(1, nameof(DoodadFuncPulse)), Func(1, nameof(DoodadFuncLogicFamilyProvider))],
            [Pressed] = [Func(2, nameof(DoodadFuncPulse)), Func(1, nameof(DoodadFuncLogicFamilyProvider))],
            [Pulled] = [Func(2, nameof(DoodadFuncPulse))]
        });
        SetField(doodads, "_phaseFuncTemplates", new Dictionary<string, Dictionary<uint, DoodadPhaseFuncTemplate>>
        {
            [nameof(DoodadFuncPulse)] = new() { [1] = new DoodadFuncPulse(), [2] = new DoodadFuncPulse { Flag = true } },
            [nameof(DoodadFuncLogicFamilyProvider)] = new() { [1] = new DoodadFuncLogicFamilyProvider() }
        });
        _previous = _singleton.GetValue(null);
        _singleton.SetValue(null, doodads);
    }

    [After(Test)]
    public void TearDown() => _singleton.SetValue(null, _previous);

    [Test]
    [Arguments(Empty, Empty, false)]
    [Arguments(Pressed, Empty, false)]
    [Arguments(Pressed, Pressed, true)]
    public async Task IsWholeGroupPressed_Plates_NeedsEachOfThem(uint second, uint third, bool expected)
    {
        var owner = Place(Plate, Pressed, Gate);

        await Assert.That(DoodadFuncPulse.IsWholeGroupPressed(owner, [owner, Place(Plate, second, Gate), Place(Plate, third, Gate)])).IsEqualTo(expected);
    }

    [Test]
    public async Task IsWholeGroupPressed_PlatesOfAnotherGate_DoNotCount()
    {
        var owner = Place(Plate, Pressed, Gate);

        await Assert.That(DoodadFuncPulse.IsWholeGroupPressed(owner, [owner, Place(Plate, Empty, Gate + 1)])).IsTrue();
    }

    [Test]
    public async Task IsWholeGroupPressed_LeverWithoutAFamily_WorksAlone()
    {
        var owner = Place(Lever, Pulled, Gate);

        await Assert.That(DoodadFuncPulse.IsWholeGroupPressed(owner, [owner, Place(Lever, Empty, Gate)])).IsTrue();
    }

    private static Doodad Place(uint template, uint phase, uint gate) => new()
    {
        TemplateId = template,
        Template = new DoodadTemplate { Id = template },
        FuncGroupId = phase,
        Spawner = new DoodadSpawner { RelatedIds = [gate] }
    };

    private static DoodadPhaseFunc Func(uint id, string type) => new() { FuncId = id, FuncType = type };

    private static void SetField(DoodadManager target, string name, object value) =>
        typeof(DoodadManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
}
