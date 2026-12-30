using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Tells an applicant what the guild decided
/// </summary>
public class SCExpeditionApplicantResultPacket(bool accepted, string expeditionName) : GamePacket(SCOffsets.SCExpeditionApplicantResultPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(accepted);
        stream.Write(expeditionName);
        return stream;
    }
}
