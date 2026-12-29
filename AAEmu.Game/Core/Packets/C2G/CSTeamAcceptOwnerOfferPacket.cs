using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Managers;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// A member answers whether they want to lead the raid
/// </summary>
public class CSTeamAcceptOwnerOfferPacket() : GamePacket(CSOffsets.CSTeamAcceptOwnerOfferPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var (teamId, candidateId, accept) = TeamLeaderOffers.ReadAnswer(stream);
        TeamManager.Instance.LeaderOffers.Answer(Connection.ActiveChar, teamId, candidateId, accept, false);
    }
}
