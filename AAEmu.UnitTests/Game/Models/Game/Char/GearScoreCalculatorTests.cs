using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

/// <summary>Uses the formulas of the shipped database.</summary>
[NotInParallel]
public class GearScoreCalculatorTests
{
    private static readonly FieldInfo s_instance = typeof(Singleton<ItemManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _previous;

    [Before(Test)]
    public void SetUp()
    {
        FormulaManager.Instance.Load();
        var items = new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null);
        SetField(items, "_grades", new Dictionary<int, GradeTemplate> { [0] = new() { HoldableDps = 1f }, [8] = new() { HoldableDps = 1.5f } });
        SetField(items, "_templates", new Dictionary<uint, ItemTemplate> { [1] = new() { Id = 1, Level = 15 }, [2] = new() { Id = 2, Level = 20 } });
        _previous = s_instance.GetValue(null);
        s_instance.SetValue(null, items);
    }

    [After(Test)]
    public void RestoreManager() => s_instance.SetValue(null, _previous);

    [Test]
    public async Task Calculate_Weapon_MultipliesLevelGradeAndSlot()
    {
        await Assert.That(GearScoreCalculator.Calculate(Sword(8))).IsEqualTo(600);
        await Assert.That(GearScoreCalculator.Calculate(Sword(0))).IsEqualTo(400);
    }

    [Test]
    public async Task Calculate_GemsAndLunastone_AddTheirLevel()
    {
        var sword = Sword(0);
        sword.SocketGemIds[0] = 1;
        sword.SocketGemIds[1] = 1;
        sword.LunaStone = 2;

        await Assert.That(GearScoreCalculator.Calculate(sword)).IsEqualTo(400 + 15 + 15 + 10);
    }

    [Test]
    public async Task Calculate_ArmorAndAccessories_UseTheirSlot()
    {
        var chest = new EquipItem(2, new ArmorTemplate { Level = 50, SlotTemplate = new WearableSlot { GearScoreMultiplier = 600 } }, 1);
        var necklace = new EquipItem(3, new AccessoryTemplate { Level = 50, SlotTemplate = new WearableSlot { GearScoreMultiplier = 340 } }, 1);
        var costume = new EquipItem(4, new ArmorTemplate { Level = 50, SlotTemplate = new WearableSlot() }, 1);

        await Assert.That(GearScoreCalculator.Calculate(chest)).IsEqualTo(300);
        await Assert.That(GearScoreCalculator.Calculate(necklace)).IsEqualTo(170);
        await Assert.That(GearScoreCalculator.Calculate(costume)).IsEqualTo(0);
    }

    private static EquipItem Sword(byte grade) =>
        new(1, new WeaponTemplate { Level = 50, HoldableTemplate = new Holdable { GearScoreMultiplier = 800 } }, 1) { Grade = grade };

    private static void SetField(ItemManager instance, string name, object value) =>
        typeof(ItemManager).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);
}
