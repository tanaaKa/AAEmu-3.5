using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSSellItemsPacket() : GamePacket(CSOffsets.CSSellItemsPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var npcObjId = stream.ReadBc();
        var unkObjId = stream.ReadBc();

        var num = stream.ReadByte();
        var items = new List<Item>();
        var locked = new HashSet<(SlotType Type, byte Slot)>();
        var missing = 0;

        for (var i = 0; i < num; i++)
        {
            var slotType = (SlotType)stream.ReadByte();
            var slot = stream.ReadByte();

            var itemId = stream.ReadUInt64();
            _ = stream.ReadUInt32(); // stack
            _ = stream.ReadDateTime(); // removeReservationTime
            _ = stream.ReadUInt32(); // type
            _ = stream.ReadUInt32(); // dbSlaveId
            _ = stream.ReadUInt32(); // type
            locked.Add((slotType, slot));

            Item item = null;
            if (slotType == SlotType.Equipment)
                item = Connection.ActiveChar.Inventory.Equipment.GetItemBySlot(slot);
            else if (slotType == SlotType.Inventory)
                item = Connection.ActiveChar.Inventory.Bag.GetItemBySlot(slot);
            //                else if (slotType == SlotType.Bank)
            //                    item = Connection.ActiveChar.Inventory.Bank[slot];
            if (item == null || item.Id != itemId)
                missing++;
            else if (!items.Contains(item))
                items.Add(item);
        }

        var npc = Connection.ActiveChar.ParentWorld.GetNpc(npcObjId);
        if (npc == null || !npc.Template.Merchant)
        {
            SlotLocks.Release(Connection.ActiveChar, locked);
            return;
        }

        if (missing > 0)
            Logger.Warn($"{missing} of {num} items {Connection.ActiveChar.Name} wants to sell are not in their slots, packet {Convert.ToHexString(stream.GetBytes())}");

        //var tasks = new List<ItemTask>();
        var money = 0;
        foreach (var item in items)
        {
            if (!item.Template.Sellable)
                continue;

            var slot = (item.SlotType, (byte)item.Slot);
            if (!Connection.ActiveChar.BuyBackItems.AddOrMoveExistingItem(ItemTaskType.StoreSell, item))
            {
                Logger.Warn($"Failed to move sold itemId {item.Id} ({item.TemplateId}) to BuyBack ItemContainer for {Connection.ActiveChar.Name}");
                continue;
            }

            locked.Remove(slot);
            // The buyback container is never saved, so the old row would bring the item back at the next login
            ItemManager.Instance.MarkItemForDbDeletion(item.Id);
            money += (int)(item.Template.Refund * ItemManager.Instance.GetGradeTemplate(item.Grade).RefundMultiplier / 100f) *
                     item.Count;
        }

        Connection.ActiveChar.ChangeMoney(SlotType.Inventory, money);
        // The client waits for an answer about every slot, also about those that were not sold
        SlotLocks.Release(Connection.ActiveChar, locked);
        /*
        Connection.ActiveChar.Money += money;
        tasks.Add(new MoneyChange(money));
        Connection.SendPacket(new SCItemTaskSuccessPacket(ItemTaskType.StoreSell, itemTasks, new List<ulong>()));
        */
    }
}
