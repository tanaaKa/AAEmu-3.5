using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Team;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Asks the raid leader whether another member may lead the raid. The layout follows client 10.0.2 with the shorter character ids of 3.5 and is not confirmed.
/// </summary>
public class SCTeamAskHandOverOwnerPacket(uint teamId, uint candidateId, TeamLeaderOfferDetails details)
    : GamePacket(SCOffsets.SCTeamAskHandOverOwnerPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(teamId);
        stream.Write(candidateId);
        details.Write(stream);
        return stream;
    }
}
