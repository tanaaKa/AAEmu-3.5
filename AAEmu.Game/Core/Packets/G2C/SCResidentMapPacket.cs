using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Marks a zone on the map as one the player is a resident of
/// </summary>
public class SCResidentMapPacket(ushort zoneGroupId, bool isResident) : GamePacket(SCOffsets.SCResidentMapPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(zoneGroupId);
        stream.Write((byte)(isResident ? 1 : 2));
        return stream;
    }
}
