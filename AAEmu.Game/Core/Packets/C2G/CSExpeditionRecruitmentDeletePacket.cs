using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader takes the notice of the guild off the recruitment board
/// </summary>
public class CSExpeditionRecruitmentDeletePacket() : GamePacket(CSOffsets.CSExpeditionRecruitmentDeletePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // Empty struct

        Logger.Debug($"ExpeditionRecruitmentDelete, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.RemoveNotice(Connection.ActiveChar);
    }
}
