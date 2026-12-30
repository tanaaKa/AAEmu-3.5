using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Result of a guild war for everybody. 0 is a draw, 1 the declarer won and 2 the defender won.
/// </summary>
public class SCExpeditionWarResultPacket(uint declarerId, uint defenderId, byte result) : GamePacket(SCOffsets.SCExpeditionWarResultPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(declarerId);
        stream.Write(defenderId);
        stream.Write(result);
        return stream;
    }
}
