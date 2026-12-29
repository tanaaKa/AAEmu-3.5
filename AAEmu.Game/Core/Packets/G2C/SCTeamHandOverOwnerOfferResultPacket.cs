using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Tells both sides what became of the offer to lead the raid. The layout follows client 10.0.2 and is not confirmed.
/// </summary>
public class SCTeamHandOverOwnerOfferResultPacket(uint teamId, uint candidateId, bool accept)
    : GamePacket(SCOffsets.SCTeamHandOverOwnerOfferResultPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(teamId);
        stream.Write(candidateId);
        stream.Write(accept);
        return stream;
    }
}
