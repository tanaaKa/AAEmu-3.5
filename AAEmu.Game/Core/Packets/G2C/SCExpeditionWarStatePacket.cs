using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// A guild war begins or ends
/// </summary>
public class SCExpeditionWarStatePacket(uint declarerId, uint defenderId, bool isStart, DateTime protectedUntil, bool isEnd) : GamePacket(SCOffsets.SCExpeditionWarStatePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(declarerId);
        stream.Write(defenderId);
        stream.Write(isStart);
        stream.Write(protectedUntil);
        stream.Write(isEnd);
        return stream;
    }
}
