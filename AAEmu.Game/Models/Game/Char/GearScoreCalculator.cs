using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Formulas;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.Game.Models.Game.Char;

/// <summary>
/// Works out the gear score the client shows in the character window.
/// </summary>
public static class GearScoreCalculator
{
    /// <summary>The multipliers are stored in hundredths.</summary>
    private const double MultiplierScale = 0.01;

    public static int Calculate(Character character)
    {
        if (character?.Equipment == null)
            return 0;

        return (int)character.Equipment.Items.ToList().OfType<EquipItem>().Sum(Calculate);
    }

    /// <summary>The score of one piece with its gems and its lunastone.</summary>
    public static double Calculate(EquipItem item)
    {
        var multiplier = item?.Template switch
        {
            WeaponTemplate weapon => weapon.HoldableTemplate?.GearScoreMultiplier ?? 0,
            ArmorTemplate armor => armor.SlotTemplate?.GearScoreMultiplier ?? 0,
            AccessoryTemplate accessory => accessory.SlotTemplate?.GearScoreMultiplier ?? 0,
            _ => 0
        };
        if (multiplier <= 0)
            return 0;

        var score = Evaluate(FormulaKind.GearScoreWeaponArmorAcc, new Dictionary<string, double>
        {
            ["item_level"] = item.Template.Level,
            ["item_grade"] = ItemManager.Instance.GetGradeTemplate(item.Grade)?.HoldableDps ?? 0,
            ["gear_score_multiplier"] = multiplier * MultiplierScale
        });

        foreach (var gemId in item.SocketGemIds)
            score += CalculateGem(FormulaKind.GearScoreSocket, gemId);

        return score + CalculateGem(FormulaKind.GearScoreEnchantingGem, item.LunaStone);
    }

    private static double CalculateGem(FormulaKind kind, uint gemId)
    {
        var gem = gemId == 0 ? null : ItemManager.Instance.GetTemplate(gemId);
        return gem == null ? 0 : Evaluate(kind, new Dictionary<string, double> { ["item_level"] = gem.Level });
    }

    /// <summary>The client cuts every part off after one decimal.</summary>
    private static double Evaluate(FormulaKind kind, Dictionary<string, double> parameters)
    {
        var formula = FormulaManager.Instance.GetFormula((uint)kind);
        return formula == null ? 0 : Math.Truncate(formula.Evaluate(parameters) * 10 + 1e-6) / 10;
    }
}
