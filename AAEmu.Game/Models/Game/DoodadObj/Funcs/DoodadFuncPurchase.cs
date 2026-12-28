using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

public class DoodadFuncPurchase : DoodadFuncTemplate
{
    // doodad_funcs
    public uint ItemId { get; set; }
    public int Count { get; set; }
    public uint CoinItemId { get; set; }
    public int CoinCount { get; set; }
    public uint CurrencyId { get; set; }

    public override void Use(BaseUnit caster, Doodad owner, uint skillId, int nextPhase = 0)
    {
        if (caster is not Character character)
            return;
        if (character.Inventory.Bag.SpaceLeftForItem(ItemId) < Count)
        {
            character.SendErrorMessage(ErrorMessageType.BagFull);
            return;
        }

        var isPack = ItemManager.Instance.IsAutoEquipTradePack(ItemId);
        character.Inventory.Bag.GetAllItemsByTemplate(CoinItemId, -1, out _, out var coins);
        if (coins >= CoinCount && isPack && !character.Inventory.TakeoffBackpack(ItemTaskType.QuestSupplyItems, true))
        {
            character.SendErrorMessage(ErrorMessageType.BackpackOccupied);
            return;
        }

        // Fewer coins than the price must not buy anything
        if (!character.Inventory.Bag.TryConsumeExact(ItemTaskType.DoodadInteraction, CoinItemId, CoinCount))
        {
            character.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        if (isPack)
        {
            if (!character.Inventory.TryEquipNewBackPack(ItemTaskType.QuestSupplyItems, ItemId, Count))
            {
                Logger.Error(string.Format("DoodadFuncPurchase: Failed to auto-equip backpack item {0} for player {1}", ItemId, character.Name));
                character.SendErrorMessage(ErrorMessageType.BackpackOccupied);
                return;
            }
        }
        else
        {
            if (!character.Inventory.Bag.AcquireDefaultItem(ItemTaskType.DoodadInteraction, ItemId, Count))
            {
                Logger.Error(string.Format("DoodadFuncPurchase: Failed to create item {0} for player {1}", ItemId, character.Name));
            }
        }
    }
}
