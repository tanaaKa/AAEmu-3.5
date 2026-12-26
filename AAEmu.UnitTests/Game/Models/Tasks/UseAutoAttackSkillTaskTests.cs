using System.Reflection;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Tasks.Skills;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Tasks;

[NotInParallel]
public class UseAutoAttackSkillTaskTests
{
    [Test]
    [Arguments(EquipmentItemSlotType.Shield, false)]
    [Arguments(EquipmentItemSlotType.OneHanded, true)]
    public async Task OffhandSwing_OnlyWithAWeapon(EquipmentItemSlotType heldInTheOffhand, bool swings)
    {
        using var managers = new SingletonScope();
        var skills = managers.Install(new SkillManager(null, null));
        SingletonScope.SetField(skills, "_skills", new Dictionary<uint, SkillTemplate> { [3] = new() { Id = 3 } });
        var fighter = new CharacterMock { ObjId = 1 };
        var template = new WeaponTemplate { Id = 7, HoldableTemplate = new Holdable { SlotTypeId = (uint)heldInTheOffhand } };
        fighter.Equipment.Items.Add(new Weapon { Id = 5, Template = template, TemplateId = template.Id, Count = 1, SlotType = SlotType.Equipment, Slot = (int)EquipmentItemSlot.Offhand });
        var task = new UseAutoAttackSkillTask(new Skill(new SkillTemplate { Id = 2 }), fighter);

        var offhand = typeof(UseAutoAttackSkillTask).GetMethod("ResolveOffhandSkill", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(task, null);

        await Assert.That(offhand != null).IsEqualTo(swings);
    }
}
