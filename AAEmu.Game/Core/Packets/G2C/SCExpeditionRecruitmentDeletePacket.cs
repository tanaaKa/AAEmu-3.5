using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The notice of the guild is off the board
/// </summary>
public class SCExpeditionRecruitmentDeletePacket() : GamePacket(SCOffsets.SCExpeditionRecruitmentDeletePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        // Empty struct
        return stream;
    }
}
