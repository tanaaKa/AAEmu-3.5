using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;

namespace AAEmu.Game.Models.Game.Char;

/// <summary>
/// The game has two items called Expansion Scroll, but its bag and warehouse windows only take one of them
/// </summary>
public static class ExpansionScrolls
{
    /// <summary>The scroll from monsters, no window asks for it</summary>
    public const uint Dropped = 40494;

    /// <summary>The scroll the bag and warehouse windows ask for</summary>
    public const uint Accepted = 8000025;

    /// <summary>
    /// Finds the item to hand out in place of another
    /// </summary>
    /// <param name="itemId">Item that would be handed out</param>
    /// <param name="isAsked">Tells if a bag or warehouse step costs this item</param>
    public static uint Replace(uint itemId, Func<uint, bool> isAsked)
    {
        return itemId == Dropped && !isAsked(Dropped) && isAsked(Accepted) ? Accepted : itemId;
    }

    /// <summary>
    /// Swaps the scrolls a player already has
    /// </summary>
    public static void ExchangeOwned(Character character)
    {
        var wanted = Replace(Dropped, CharacterManager.Instance.IsExpandItem);
        if (wanted == Dropped)
            return;

        foreach (var container in new[] { character.Inventory.Bag, character.Inventory.Warehouse })
        {
            if (!container.GetAllItemsByTemplate(Dropped, -1, out _, out var count) || count <= 0)
                continue;

            var taken = container.ConsumeItem(ItemTaskType.Conversion, Dropped, count, null);
            if (taken > 0)
                container.AcquireDefaultItem(ItemTaskType.Conversion, wanted, taken);
        }
    }
}
