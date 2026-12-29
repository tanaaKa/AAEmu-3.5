using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Items;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// What was in a crate. The layout is the one of client 8.0 and not confirmed for 3.5.
/// </summary>
/// <remarks>
/// It is not known which of the two numbers says how many items follow, so both of them do.
/// </remarks>
public class SCGachaLootPackItemResultPacket(ErrorMessageType error, IReadOnlyList<Item> items, bool finish)
    : GamePacket(SCOffsets.SCGachaLootPackItemResultPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((short)error);
        if (error != ErrorMessageType.NoErrorMessage)
            return stream;

        stream.Write(items.Count);
        stream.Write(items.Count);
        stream.Write(finish);
        foreach (var item in items)
            stream.Write(item);
        return stream;
    }
}
