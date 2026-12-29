using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The numbers on the resident board
/// </summary>
public class SCResidentBalanceInfoPacket(ushort zoneGroupId, uint characterId, int memberCount, int points, int zonePoints, long money)
    : GamePacket(SCOffsets.SCResidentBalanceInfoPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(zoneGroupId);
        stream.Write(characterId);
        stream.Write(memberCount);
        stream.Write(points);
        stream.Write(zonePoints);
        stream.Write(money);
        return stream;
    }
}
