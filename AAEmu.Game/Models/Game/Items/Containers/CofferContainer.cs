using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;

namespace AAEmu.Game.Models.Game.Items.Containers;

public class CofferContainer(uint ownerId, bool createWithNewId)
    : ItemContainer(ownerId, SlotType.Trade, createWithNewId, null)
{
    public byte CofferPermission { get; set; } = 0;
    public ChestType CofferType { get; set; }

    /// <summary>The chest these items are in</summary>
    public DoodadCoffer Coffer { get; set; }

    /// <summary>
    /// Whether the character has the chest open. Without this a forged request could reach into any chest or bag.
    /// </summary>
    public bool IsOpenedBy(ICharacter character) => character != null && Coffer?.OpenedBy?.Id == character.Id;

    // Coffers are considered trade windows in the item manipulation code

    private bool CanAcceptTemplate(ItemTemplate itemTemplate)
    {
        // All Chests will not accept timed items 
        if (itemTemplate.ExpAbsLifetime > 0 ||
            itemTemplate.ExpOnlineLifetime > 0 ||
            itemTemplate.ExpDate > 0)
            return false;

        // Some chests only take certain kinds of items
        if (Coffer?.PrivateCoffer?.AllowedItemCategoryIds is { Count: > 0 } categories && !categories.Contains(itemTemplate.CategoryId))
            return false;

        // Otherwordly Storage Chest will accept pretty much any other item
        if (CofferType == ChestType.Otherworldly)
            return true;

        // Normal Coffer/Chest will accept anything that can't be bound 
        if (itemTemplate.BindType == ItemBindType.BindOnPickup)
            return false;
        if (itemTemplate.BindType == ItemBindType.BindOnPickupPack)
            return false;

        // All other cases should be good (if the item itself isn't bound yet)
        return true;
    }

    public override bool CanAccept(Item item, int targetSlot)
    {
        return item == null || ((CofferType == ChestType.Otherworldly || !item.HasFlag(ItemFlag.SoulBound)) &&
                                CanAcceptTemplate(item.Template) &&
                                base.CanAccept(item, targetSlot));
    }

    public override void Delete()
    {
        // Destroy associated items if any left in this coffer
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            var item = Items[i];
            Logger.Warn($"Destroying item {item.Id} from coffer item_container {ContainerId} due to delete");
            item.HoldingContainer.RemoveItem(ItemTaskType.Invalid, item, true);
        }

        // Delete container
        base.Delete();
    }
}
