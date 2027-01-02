using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>Tells the client that a character fights with a lent level, 0 ends it</summary>
public class SCBalanceLevelChangedPacket(uint objId, byte level) : GamePacket(SCOffsets.SCBalanceLevelChangedPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.WriteBc(objId);
        stream.Write(level);

        return stream;
    }
}
