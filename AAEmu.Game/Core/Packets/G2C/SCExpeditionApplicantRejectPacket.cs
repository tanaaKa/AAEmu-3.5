using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// An applicant was turned down
/// </summary>
public class SCExpeditionApplicantRejectPacket(uint characterId) : GamePacket(SCOffsets.SCExpeditionApplicantRejectPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(characterId);
        return stream;
    }
}
