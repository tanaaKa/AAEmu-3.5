using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Skills.DynamicEffects;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Sent for OK in the window of a box that lets the player choose what it gives
/// </summary>
public class CSBagHandleSelectiveItemsPacket() : GamePacket(CSOffsets.CSBagHandleSelectiveItemsPacket, 5)
{
    private const int UnknownBytes = 8;

    internal SlotType BoxSlotType { get; private set; }
    internal byte BoxSlot { get; private set; }

    /// <summary>Places in the list of the box, the first one is 1</summary>
    internal List<uint> Picks { get; } = [];

    public override void Read(PacketStream stream)
    {
        ReadFields(stream);
        SelectiveItemBox.Open(Connection.ActiveChar, BoxSlotType, BoxSlot, Picks);
    }

    internal void ReadFields(PacketStream stream)
    {
        BoxSlotType = (SlotType)stream.ReadByte();
        BoxSlot = stream.ReadByte();

        // The same in every packet recorded so far
        stream.ReadBytes(UnknownBytes);

        var count = stream.ReadByte();
        for (var i = 0; i < count && stream.LeftBytes >= sizeof(uint); i++)
            Picks.Add(stream.ReadUInt32());
    }
}
