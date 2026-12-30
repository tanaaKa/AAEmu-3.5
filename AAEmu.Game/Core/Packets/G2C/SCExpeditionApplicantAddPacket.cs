using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The application was sent
/// </summary>
public class SCExpeditionApplicantAddPacket(uint expeditionId) : GamePacket(SCOffsets.SCExpeditionApplicantAddPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(expeditionId);
        return stream;
    }
}
