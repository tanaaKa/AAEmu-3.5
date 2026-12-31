using System.Numerics;
using System.Reflection;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

[NotInParallel]
public class DoodadFuncSpawnTests
{
    private const uint Closed = 6614;
    private const uint Opened = 6615;
    private const uint Empty = 6617;
    private const uint Examine = 14149;

    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];

    [After(Test)]
    public void TearDown()
    {
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
    }

    [Test]
    public async Task Use_WellOfTheHiddenRelic_GivesTheRelicWithTheSameUse()
    {
        var loot = new RecordingLoot();
        InstallWell(loot);
        var well = new Doodad { Template = new DoodadTemplate { Id = 2936 }, FuncGroupId = Closed };

        well.Use(new CharacterMock { Id = 5 }, Examine);

        await Assert.That(loot.Uses).IsEqualTo(1);
        await Assert.That(well.FuncGroupId).IsEqualTo(Empty);
    }

    [Test]
    public async Task Use_OtherSkill_LeavesTheWellAlone()
    {
        var loot = new RecordingLoot();
        InstallWell(loot);
        var well = new Doodad { Template = new DoodadTemplate { Id = 2936 }, FuncGroupId = Closed };

        well.Use(new CharacterMock { Id = 5 }, Examine + 1);

        await Assert.That(loot.Uses).IsEqualTo(0);
        await Assert.That(well.FuncGroupId).IsEqualTo(Closed);
    }

    [Test]
    [Arguments(0f, 0f, 0f, 3f)]
    [Arguments(0f, 180f, 0f, -3f)]
    [Arguments(90f, 0f, -3f, 0f)]
    public async Task PlaceBeside_TurnsWithTheDoodad(float yaw, float angle, float x, float y)
    {
        var place = DoodadFuncSpawn.PlaceBeside(new Vector3(100f, 200f, 30f), yaw.DegToRad(), 3f, angle);

        await Assert.That(Vector3.Distance(place, new Vector3(100f + x, 200f + y, 30f))).IsLessThan(0.001f);
    }

    private void InstallWell(RecordingLoot loot)
    {
        var doodads = new DoodadManager(
            Mock.Of<IObjectIdManager>().Object,
            Mock.Of<IDoodadIdManager>().Object,
            Mock.Of<IItemManager>().Object,
            new Lazy<IHousingManager>(() => Mock.Of<IHousingManager>().Object),
            Mock.Of<ISusManager>().Object);
        SetField(doodads, "_funcsByGroups", new Dictionary<uint, List<DoodadFunc>>
        {
            [Closed] = [new DoodadFunc { GroupId = Closed, FuncId = 24, FuncType = "DoodadFuncSpawn", SkillId = Examine, NextPhase = (int)Opened }],
            [Opened] = [new DoodadFunc { GroupId = Opened, FuncId = 1721, FuncType = "DoodadFuncLootItem", NextPhase = (int)Empty }]
        });
        SetField(doodads, "_phaseFuncs", new Dictionary<uint, List<DoodadPhaseFunc>>());
        SetField(doodads, "_funcTemplates", new Dictionary<string, Dictionary<uint, DoodadFuncTemplate>>
        {
            ["DoodadFuncSpawn"] = new() { [24] = new DoodadFuncSpawn { Id = 24, Summon = new SpawnEffect { OwnerTypeId = BaseUnitType.Npc, SubType = 1610 } } },
            ["DoodadFuncLootItem"] = new() { [1721] = loot }
        });
        Install(doodads);

        var skills = new SkillManager(Mock.Of<IAnimationManager>().Object, Mock.Of<IPlotManager>().Object);
        SetField(skills, "_skills", new Dictionary<uint, SkillTemplate>());
        Install(skills);
    }

    private void Install<T>(T instance) where T : Singleton<T>
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }

    private static void SetField<T>(T target, string name, object value) =>
        typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private sealed class RecordingLoot : DoodadFuncTemplate
    {
        public int Uses { get; private set; }

        public override void Use(BaseUnit caster, Doodad owner, uint skillId, int nextPhase = 0)
        {
            Uses++;
            owner.ToNextPhase = true;
        }
    }
}
