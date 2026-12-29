using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The contribution points of a resident
/// </summary>
public class SCResidentInfoPacket(ushort zoneGroupId, uint characterId, int points) : GamePacket(SCOffsets.SCResidentInfoPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(zoneGroupId);
        stream.Write(characterId);
        stream.Write(points);
        return stream;
    }
}
