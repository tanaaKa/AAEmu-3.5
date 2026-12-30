using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSUnbondDoodadPacket() : GamePacket(CSOffsets.CSUnbondDoodadPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var characterObjId = stream.ReadBc();
        var doodadObjId = stream.ReadBc();

        if (Connection.ActiveChar.ObjId != characterObjId || Connection.ActiveChar.Bonding == null || Connection.ActiveChar.Bonding.ObjId != doodadObjId)
            return;

        Connection.ActiveChar.LeaveSeat();
    }
}
