using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Managers;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The raid leader answers whether another member may lead the raid
/// </summary>
public class CSTeamAcceptHandOverOwnerPacket() : GamePacket(CSOffsets.CSTeamAcceptHandOverOwnerPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var (teamId, candidateId, accept) = TeamLeaderOffers.ReadAnswer(stream);
        TeamManager.Instance.LeaderOffers.Answer(Connection.ActiveChar, teamId, candidateId, accept, true);
    }
}
