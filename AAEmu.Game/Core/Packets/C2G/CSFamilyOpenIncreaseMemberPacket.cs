using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The steward makes room for one more member
/// </summary>
public class CSFamilyOpenIncreaseMemberPacket() : GamePacket(CSOffsets.CSFamilyOpenIncreaseMemberPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // Empty struct

        Logger.Debug($"FamilyOpenIncreaseMember, {Connection.ActiveChar?.Name}");
        FamilyManager.Instance.IncreaseMemberLimit(Connection.ActiveChar);
    }
}
