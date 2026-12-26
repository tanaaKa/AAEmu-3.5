using System.Numerics;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Spheres;

namespace AAEmu.UnitTests.Game.GameData;

[NotInParallel]
public class SphereGameDataTests
{
    private const uint ItemSphere = 500;
    private const uint SphereQuestId = 2007;
    private const uint SphereComponent = 11;
    private const uint OtherComponentOfTheQuest = 12;
    private const uint ComponentOfAnotherQuest = 16318;

    private static readonly FieldInfo s_questManager =
        typeof(Singleton<QuestManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly FieldInfo s_clientSpheres =
        typeof(SphereQuestManager).GetField("_sphereQuests", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _previousQuestManager;
    private object _previousSpheres;

    [Before(Test)]
    public void Setup()
    {
        _previousQuestManager = s_questManager.GetValue(null);
        _previousSpheres = s_clientSpheres.GetValue(null);

        var quests = new QuestManager(Mock.Of<ITaskManager>().Object, Mock.Of<IZoneManager>().Object);
        var components = (Dictionary<uint, QuestComponentTemplate>)typeof(QuestManager)
            .GetField("_componentTemplates", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(quests)!;
        var quest = new QuestTemplate { Id = SphereQuestId };
        components[SphereComponent] = new QuestComponentTemplate(quest) { Id = SphereComponent };
        components[OtherComponentOfTheQuest] = new QuestComponentTemplate(quest) { Id = OtherComponentOfTheQuest };
        components[ComponentOfAnotherQuest] = new QuestComponentTemplate(new QuestTemplate { Id = 3869 }) { Id = ComponentOfAnotherQuest };
        s_questManager.SetValue(null, quests);

        s_clientSpheres.SetValue(null, Activator.CreateInstance(s_clientSpheres.FieldType));
        var spheres = (System.Collections.IDictionary)s_clientSpheres.GetValue(null)!;
        spheres.Add(1u, new List<SphereQuest>
        {
            new() { QuestId = SphereQuestId, ComponentId = SphereComponent, Xyz = new Vector3(100, 100, 0), Radius = 10 },
            new() { QuestId = 3869, ComponentId = ComponentOfAnotherQuest, Xyz = new Vector3(500, 500, 0), Radius = 10 }
        });
    }

    [After(Test)]
    public void Teardown()
    {
        s_questManager.SetValue(null, _previousQuestManager);
        s_clientSpheres.SetValue(null, _previousSpheres);
    }

    [Test]
    [Arguments(AreaSphereTriggerCondition.TriggerOnceInRuntime, SphereComponent, 100f, true)]
    [Arguments(AreaSphereTriggerCondition.TriggerOnceInRuntime, SphereComponent, 200f, false)]
    // Reusable spheres count for every step of their quest
    [Arguments(AreaSphereTriggerCondition.TriggerOnceInRuntime, OtherComponentOfTheQuest, 100f, false)]
    [Arguments(AreaSphereTriggerCondition.TriggerEveryNTimeAfter, OtherComponentOfTheQuest, 100f, true)]
    // The item belongs to the sphere of another quest, the step has one of its own
    [Arguments(AreaSphereTriggerCondition.TriggerOnceInRuntime, ComponentOfAnotherQuest, 500f, true)]
    [Arguments(AreaSphereTriggerCondition.TriggerEveryNTimeAfter, ComponentOfAnotherQuest, 100f, false)]
    public async Task IsInsideAreaSphere_AcceptsTheSphereOfTheStep(AreaSphereTriggerCondition trigger, uint component, float place, bool inside)
    {
        var data = new SphereGameData();
        SetField(data, "_spheres", new Dictionary<uint, Spheres>
        {
            [ItemSphere] = new() { Id = ItemSphere, SphereDetailType = "SphereQuest", SphereDetailId = 9, TriggerConditionId = trigger }
        });
        SetField(data, "_sphereQuests", new Dictionary<uint, SphereQuests> { [9] = new() { Id = 9, QuestId = SphereQuestId } });

        var found = data.IsInsideAreaSphere(ItemSphere, 0, new Vector3(place, place, 0), component);

        await Assert.That(found != null).IsEqualTo(inside);
    }

    private static void SetField(SphereGameData data, string name, object value) =>
        typeof(SphereGameData).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(data, value);
}
