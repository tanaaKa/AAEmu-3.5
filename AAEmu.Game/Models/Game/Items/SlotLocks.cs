using AAEmu.Game.Core.Packets;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Models.Game.Items;

/// <summary>
/// The client locks the slots it names in a request until the server answers for each of them.
/// As long as any slot is locked it does not repeat the use of an item (shift and right click).
/// </summary>
public static class SlotLocks
{
    private static readonly TimeSpan s_releaseInterval = TimeSpan.FromSeconds(10);

    /// <summary>Money and the two slots of the AA points, which the client locks for payments</summary>
    private static readonly SlotType[] s_paymentSlots = [SlotType.System, SlotType.AaPoint, SlotType.AutoUseAaPoint];

    public static void Release(Character player, IEnumerable<(SlotType Type, byte Slot)> slots)
    {
        var packets = new CompressedGamePackets();
        foreach (var (type, slot) in slots)
            packets.AddPacket(new SCUnlockCurrencySlotPacket(type, slot));

        if (packets.Packets.Count > 0)
            player.SendPacket(packets);
    }

    public static void ReleaseMoney(Character player) => player.SendPacket(new SCUnlockCurrencySlotPacket(SlotType.System, 0));

    /// <summary>
    /// Frees whatever is still locked when a player uses an item from a stack.
    /// All earlier requests are answered by then, so only the slot of this item may stay locked.
    /// </summary>
    public static void ReleaseForgotten(Character player, ulong usedItemId, DateTime now)
    {
        if (player.Inventory?.Bag is not { } bag || bag.GetItemByItemId(usedItemId) is not { Template.MaxCount: > 1 })
            return;

        if (now - player.SlotLocksReleasedAt < s_releaseInterval)
            return;

        player.SlotLocksReleasedAt = now;
        Release(player, GetIdleSlots(player, usedItemId));
    }

    internal static List<(SlotType Type, byte Slot)> GetIdleSlots(Character player, ulong usedItemId)
    {
        var idle = s_paymentSlots.Select(type => (type, (byte)0)).ToList();
        foreach (var container in new[] { player.Inventory.Bag, player.Inventory.Equipment })
        {
            if (container == null)
                continue;

            for (var slot = 0; slot < Math.Min(container.ContainerSize, byte.MaxValue); slot++)
            {
                if (container.GetItemBySlot(slot)?.Id != usedItemId)
                    idle.Add((container.ContainerType, (byte)slot));
            }
        }

        return idle;
    }
}
