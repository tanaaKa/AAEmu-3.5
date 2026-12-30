using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The application was taken back
/// </summary>
public class SCExpeditionApplicantDeletePacket(uint expeditionId) : GamePacket(SCOffsets.SCExpeditionApplicantDeletePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(expeditionId);
        return stream;
    }
}
