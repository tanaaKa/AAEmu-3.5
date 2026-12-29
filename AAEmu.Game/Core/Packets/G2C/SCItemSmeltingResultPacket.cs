using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Result of refining an item. The layout is the one of client 10.0.2 and not confirmed for 3.5.
/// </summary>
/// <param name="result">0 is a failure, 1 a success and 2 a great success</param>
/// <param name="byMail">Whether the item was sent by mail because the bag is full</param>
public class SCItemSmeltingResultPacket(sbyte result, bool byMail, ulong itemId, uint templateId)
    : GamePacket(SCOffsets.SCItemSmeltingResultPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((sbyte)0);
        stream.Write(result);
        stream.Write(byMail);
        stream.Write((long)itemId);
        stream.Write(templateId);
        return stream;
    }
}
