using System.Globalization;
using System.Reflection;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Formulas;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.NPChar;

[NotInParallel]
public class NpcDamageBonusTests
{
    private readonly FieldInfo _singleton = typeof(Singleton<FormulaManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _previous;

    [Before(Test)]
    public void SetUp()
    {
        _previous = _singleton.GetValue(null);
        var formulas = Formulas();
        _singleton.SetValue(null, formulas);
        typeof(FormulaManager).GetField("_unitFormulas", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(formulas,
            new Dictionary<FormulaOwnerType, Dictionary<UnitFormulaKind, UnitFormula>>
            {
                [FormulaOwnerType.Npc] = new() { [UnitFormulaKind.Str] = Hundred(), [UnitFormulaKind.Dex] = Hundred(), [UnitFormulaKind.Int] = Hundred() }
            });
    }

    [After(Test)]
    public void TearDown() => _singleton.SetValue(null, _previous);

    /// <summary>
    /// "Toxic Zone" gives the boss of Howling Abyss 1000 thousandths, that is one point of damage per second and not a thousand
    /// </summary>
    [Test]
    [Arguments(UnitAttribute.MainhandDps)]
    [Arguments(UnitAttribute.RangedDps)]
    [Arguments(UnitAttribute.SpellDps)]
    public async Task Dps_FlatBonus_IsInThousandths(UnitAttribute attribute)
    {
        var npc = new Npc { Template = new NpcTemplate { Scale = 1f } };
        int Value() => attribute switch { UnitAttribute.MainhandDps => npc.Dps, UnitAttribute.RangedDps => npc.RangedDps, _ => npc.MDps };
        var before = Value();

        npc.AddBonus(1, new Bonus { Template = new BonusTemplate { Attribute = attribute, ModifierType = UnitModifierType.Value }, Value = 1000 });

        await Assert.That(Value() - before).IsEqualTo(1000);
    }

    private static FormulaManager Formulas()
    {
        var formulas = new FormulaManager();
        typeof(FormulaManager).GetProperty(nameof(FormulaManager.CalculationEngine))!
            .SetValue(formulas, new Jace.CalculationEngine(new Jace.JaceOptions { CultureInfo = CultureInfo.InvariantCulture }));
        return formulas;
    }

    private static UnitFormula Hundred()
    {
        var formula = new UnitFormula { TextFormula = "100" };
        formula.Prepare();
        return formula;
    }
}
