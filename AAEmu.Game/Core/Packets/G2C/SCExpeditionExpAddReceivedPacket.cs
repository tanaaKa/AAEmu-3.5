using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Tells the members of a guild how much experience the guild got
/// </summary>
public class SCExpeditionExpAddReceivedPacket(uint addedExp) : GamePacket(SCOffsets.SCExpeditionExpAddReceivedPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(addedExp);
        return stream;
    }
}
