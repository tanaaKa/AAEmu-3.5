using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Until when the guild is safe from wars
/// </summary>
public class SCSetExpeditionProtectDatePacket(DateTime until) : GamePacket(SCOffsets.SCSetExpeditionProtectDatePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(until);
        return stream;
    }
}
