using AAEmu.Game.Models.Game.Items;

namespace AAEmu.Game.Models.Game.Char;

public partial class Character
{
    /// <summary>The level a match under equal conditions lends to everybody in it, 0 outside of one</summary>
    internal byte BalanceLevel { get; private set; }

    internal override bool IgnoresGear => BalanceLevel > 0;

    private byte StatLevel => BalanceLevel > 0 ? BalanceLevel : Level;

    private IEnumerable<Item> StatGear => IgnoresGear ? [] : Equipment.Items;

    private Weapon StatWeapon(EquipmentItemSlot slot) => IgnoresGear ? null : (Weapon)Equipment.GetItemBySlot((int)slot);

    /// <summary>
    /// Lends the character a level and leaves its gear out of its stats. The gear stays on, because skills ask for weapons.
    /// </summary>
    /// <param name="level">0 brings the own level and gear back</param>
    internal void SetBalanceLevel(byte level)
    {
        if (BalanceLevel == level)
            return;

        BalanceLevel = level;
        UpdateGearBonuses(null, null);
    }
}
