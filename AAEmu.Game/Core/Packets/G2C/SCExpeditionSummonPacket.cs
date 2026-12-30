using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Lets the client of a called guild member cast the skill that takes it there
/// </summary>
public class SCExpeditionSummonPacket() : GamePacket(SCOffsets.SCExpeditionSummonPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        // Empty struct
        return stream;
    }
}
