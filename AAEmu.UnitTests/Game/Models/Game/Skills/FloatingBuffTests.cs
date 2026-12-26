using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Buffs;
using AAEmu.Game.Models.Game.Skills.SkillControllers;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Skills;

[NotInParallel]
public class FloatingBuffTests
{
    private const uint ControllerId = 7;
    private static readonly FieldInfo s_skillManager = Instance<SkillManager>();
    private static readonly FieldInfo s_tickManager = Instance<TickManager>();
    private object _previousSkillManager;
    private object _previousTickManager;

    [Before(Test)]
    public void Setup()
    {
        _previousSkillManager = s_skillManager.GetValue(null);
        _previousTickManager = s_tickManager.GetValue(null);
        s_tickManager.SetValue(null, new TickManager());
    }

    [After(Test)]
    public void Teardown()
    {
        s_skillManager.SetValue(null, _previousSkillManager);
        s_tickManager.SetValue(null, _previousTickManager);
    }

    [Test]
    [Arguments(6000, 8000, 6f, 8f, 4f)]
    [Arguments(6000, 0, 6f, 3f, 4f)]
    [Arguments(0, 0, 1.5f, 3f, 0.5f)]
    public async Task Launch_UsesHeightAndSpeedOfTheController(int height, int speed, float liftHeight, float liftSpeed, float liftDuration)
    {
        var controller = new SkillControllerTemplate { KindId = (uint)SkillControllerKind.Floating };
        controller.Value[0] = height;
        controller.Value[1] = speed;
        var skills = new SkillManager(null, null);
        typeof(SkillManager).GetField("_effects", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(skills,
            new Dictionary<string, Dictionary<uint, EffectTemplate>> { ["SkillController"] = new() { [ControllerId] = controller } });
        s_skillManager.SetValue(null, skills);

        // The lift columns are what the data holds for every such buff
        var template = new BuffTemplate
        {
            Id = 1, SkillControllerId = ControllerId, Duration = 4000, GlidingLiftHeight = 1.5f, GlidingLiftSpeed = 3f, GlidingLiftDuration = 0.5f
        };
        var target = new Npc { ObjId = 2, Hp = 1 };
        var caster = new Npc { ObjId = 3, Hp = 1 };
        var buff = new Buff(target, caster, new SkillCasterUnit(caster.ObjId), template, null, DateTime.UtcNow);

        typeof(BuffTemplate).GetMethod("ApplySpecialProperties", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(template, [caster, target, buff]);

        var lift = target.ActiveSkillController;
        await Assert.That(lift).IsTypeOf<FloatingSkillController>();
        await Assert.That(Read(lift, "_liftHeight")).IsEqualTo(liftHeight);
        await Assert.That(Read(lift, "_liftSpeed")).IsEqualTo(liftSpeed);
        await Assert.That(Read(lift, "_liftDuration")).IsEqualTo(liftDuration);
    }

    private static float Read(SkillController controller, string name) =>
        (float)typeof(FloatingSkillController).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(controller)!;

    private static FieldInfo Instance<T>() where T : class =>
        typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
}
