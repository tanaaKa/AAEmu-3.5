using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSFamilyLeavePacket() : GamePacket(CSOffsets.CSFamilyLeavePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        FamilyManager.Instance.LeaveByChoice(Connection.ActiveChar);
        Logger.Debug("FamilyLeave");
    }
}
