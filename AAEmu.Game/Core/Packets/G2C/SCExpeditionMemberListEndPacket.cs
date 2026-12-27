using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Closes the member list. The client keeps the members tab and the invitation of the guild window locked until it arrives.
/// </summary>
public class SCExpeditionMemberListEndPacket(uint total, uint id)
    : GamePacket(SCOffsets.SCExpeditionMemberListEndPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(total);
        stream.Write(id); // expedition id
        return stream;
    }
}
