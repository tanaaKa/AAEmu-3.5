using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.Game.Models.Game.InstantGame;

/// <summary>
/// The roles of the arenas with equal conditions. A role stands in for the stats of the gear and leaves the skills alone.
/// </summary>
public static class ArenaRoles
{
    public const uint DefensiveFighter = 16453;
    public const uint OffensiveFighter = 16454;
    public const uint RangedRogue = 16455;
    public const uint WarMage = 16456;
    public const uint MeleeRogue = 16516;
    public const uint WarPriest = 16517;
    public const uint ShieldMage = 16518;
    public const uint ShieldPriest = 16519;

    /// <summary>The role for somebody who did not choose one in time</summary>
    public static uint Choose(IReadOnlyCollection<uint> offered, BotStyle style, WeaponWieldKind wield, bool hasShield)
    {
        var role = style switch
        {
            BotStyle.Healer => hasShield ? ShieldPriest : WarPriest,
            BotStyle.Mage => hasShield ? ShieldMage : WarMage,
            BotStyle.Archer => RangedRogue,
            _ when hasShield => DefensiveFighter,
            _ when wield == WeaponWieldKind.TwoHanded => OffensiveFighter,
            _ => MeleeRogue
        };
        return offered.Contains(role) ? role : offered.Min();
    }

    internal static uint ChooseFor(Character character, IReadOnlyCollection<uint> offered)
    {
        var offhand = character.Equipment.GetItemBySlot((int)EquipmentItemSlot.Offhand)?.Template as WeaponTemplate;
        var hasShield = (EquipmentItemSlotType?)offhand?.HoldableTemplate?.SlotTypeId == EquipmentItemSlotType.Shield;
        return Choose(offered, BotBuildRules.StyleOf(BotBuilds.TreesOf(character)), character.GetWeaponWieldKind(), hasShield);
    }
}
