using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// What a guild war costs
/// </summary>
public class SCExpeditionWarDeclarationMoneyPacket(uint targetObjId, uint fee) : GamePacket(SCOffsets.SCExpeditionWarDeclarationMoneyPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.WriteBc(targetObjId);
        stream.Write(fee);
        return stream;
    }
}
