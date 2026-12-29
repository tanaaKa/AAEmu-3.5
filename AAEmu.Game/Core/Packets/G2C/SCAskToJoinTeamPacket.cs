using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCAskToJoinTeamPacket(uint teamId, uint senderId, string senderName, bool isParty)
    : GamePacket(SCOffsets.SCAskToJoinTeamPacket, 5)
{
    public uint SenderId => senderId;

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(teamId);
        stream.Write(senderId);
        stream.Write(senderName);
        stream.Write(isParty);
        stream.Write(0UL); // logEventId, without it the client throws the invite away
        return stream;
    }
}
