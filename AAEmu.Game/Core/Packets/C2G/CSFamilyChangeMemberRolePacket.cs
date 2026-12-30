using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The steward gives a member a role
/// </summary>
public class CSFamilyChangeMemberRolePacket() : GamePacket(CSOffsets.CSFamilyChangeMemberRolePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var memberId = stream.ReadUInt32();
        var role = stream.ReadInt32();

        Logger.Debug($"FamilyChangeMemberRole, {Connection.ActiveChar?.Name}");
        FamilyManager.Instance.ChangeMemberRole(Connection.ActiveChar, memberId, role);
    }
}
