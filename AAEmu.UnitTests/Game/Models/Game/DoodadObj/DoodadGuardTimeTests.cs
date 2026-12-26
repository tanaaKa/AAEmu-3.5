using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.UnitTests.Utils.Mocks;

using DoodadGroups = AAEmu.Game.Models.Game.CommonFarm.DoodadGroups;

namespace AAEmu.UnitTests.Game.Models.Game.DoodadObj;

[NotInParallel]
public class DoodadGuardTimeTests
{
    private const uint Group = 1;
    private static readonly DateTime s_plantTime = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];

    [After(Test)]
    public void Teardown()
    {
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
        _singletons.Clear();
    }

    [Test]
    [Arguments(-1, false)]
    [Arguments(0, false)]
    [Arguments(1, true)]
    public async Task IsPublicPropertyByAge_AtTheDeadline_BecomesPublicAfterIt(int ticksFromDeadline, bool expected)
    {
        InstallGuardTime(3600);
        var now = s_plantTime.AddHours(1).AddTicks(ticksFromDeadline);

        await Assert.That(CreateDoodad(s_plantTime).IsPublicPropertyByAge(now)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(3600u, 1800, true)]
    [Arguments(3600u, 7200, false)]
    [Arguments(172_800u, 129_600, true)]
    [Arguments(0u, 172_800, true)]
    public async Task Use_PlantOfSomebodyElse_IsTheftOnlyWhileItIsGuarded(uint guardTime, int ageSeconds, bool theft)
    {
        InstallGuardTime(guardTime);
        var doodadManager = new DoodadManager(
            Mock.Of<IObjectIdManager>().Object,
            Mock.Of<IDoodadIdManager>().Object,
            Mock.Of<IItemManager>().Object,
            new Lazy<IHousingManager>(() => Mock.Of<IHousingManager>().Object),
            Mock.Of<ISusManager>().Object);
        // A function that gives nothing lets Use reach its theft decision without executing a gameplay effect
        SetField(doodadManager, "_funcsByGroups", new Dictionary<uint, List<DoodadFunc>>
        {
            [0] = [new DoodadFunc { SkillId = 0, FuncType = "TestNoOp" }]
        });
        Install(doodadManager);
        var skillManager = new SkillManager(Mock.Of<IAnimationManager>().Object, Mock.Of<IPlotManager>().Object);
        SetField(skillManager, "_skills", new Dictionary<uint, SkillTemplate>());
        Install(skillManager);
        var criminal = new CharacterMock { Id = 99 };
        var doodad = CreateDoodad(DateTime.UtcNow.AddSeconds(-ageSeconds));

        doodad.Use(criminal);

        await Assert.That(doodad.EvidenceRequests.Count).IsEqualTo(theft ? 1 : 0);
        if (theft)
            await Assert.That(doodad.EvidenceRequests[0]).IsSameReferenceAs(criminal);
    }

    private void InstallGuardTime(uint seconds)
    {
        var gameData = new CommonFarmGameData();
        SetField(gameData, "_doodadGroups", new Dictionary<uint, DoodadGroups> { [Group] = new() { Id = Group, GuardOnFieldTime = seconds } });
        Install(gameData);
    }

    private static RecordingDoodad CreateDoodad(DateTime plantTime)
    {
        return new RecordingDoodad
        {
            PlantTime = plantTime,
            OwnerId = 42,
            OwnerType = DoodadOwnerType.Character,
            Template = new DoodadTemplate { GroupId = Group }
        };
    }

    private void Install<T>(T instance) where T : Singleton<T>
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }

    private static void SetField<T>(T target, string name, object value) =>
        typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);

    private sealed class RecordingDoodad : Doodad
    {
        public List<Character> EvidenceRequests { get; } = [];

        internal override Doodad GenerateTheftEvidence(Character criminal)
        {
            EvidenceRequests.Add(criminal);
            return null;
        }
    }
}
