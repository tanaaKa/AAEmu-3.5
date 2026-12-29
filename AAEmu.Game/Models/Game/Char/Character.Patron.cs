using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Char;

public partial class Character
{
    /// <summary>
    /// The client unlocks repairs from the bag and the auction house button with this buff
    /// </summary>
    public bool IsPatron => Buffs.CheckBuff((uint)BuffConstants.Patron);

    /// <summary>
    /// Points the client is told, premium_grades asks for one point for the Patron grade
    /// </summary>
    internal int PremiumPoint => AccountPayment.IsPatronAccount(AccountId) ? 1 : 0;

    /// <summary>
    /// Grade in premium_grades, 2 is Patron and 1 is an account without it
    /// </summary>
    internal byte PremiumGrade => (byte)(PremiumPoint + 1);

    /// <summary>
    /// Percentage added to the experience from hunting and from using labor
    /// </summary>
    [UnitAttribute(UnitAttribute.ExpMul)]
    public float ExpMul => (float)CalculateWithBonuses(0d, UnitAttribute.ExpMul);

    /// <summary>
    /// Gives the Patron buff and the Daru Blessing to a character whose account has the status. Both have no end and are never saved, so they have to be given at every login.
    /// </summary>
    internal void GivePatronBuff()
    {
        if (Connection?.Payment?.PremiumState != true)
            return;

        if (!IsPatron)
            Buffs.AddBuff((uint)BuffConstants.Patron, this);
        // The marketplace shows "Subscription active" with this one
        if (!Buffs.CheckBuff((uint)BuffConstants.DaruBlessing))
            Buffs.AddBuff((uint)BuffConstants.DaruBlessing, this);
    }

    /// <summary>
    /// Adds experience from hunting or from using labor, which are the two sources that experience buffs raise
    /// </summary>
    public void AddBoostedExp(int experience, bool shouldAddAbilityExp) =>
        AddExp(BoostExp(experience, ExpMul), shouldAddAbilityExp);

    internal static int BoostExp(int experience, float percent) =>
        experience <= 0 ? experience : (int)(experience * Math.Max(0d, 100d + percent) / 100d);
}
