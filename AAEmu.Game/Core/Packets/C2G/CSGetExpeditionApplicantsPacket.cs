using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader opens the list of applicants
/// </summary>
public class CSGetExpeditionApplicantsPacket() : GamePacket(CSOffsets.CSGetExpeditionApplicantsPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // Empty struct

        Logger.Debug($"GetExpeditionApplicants, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.SendApplicants(Connection.ActiveChar);
    }
}
