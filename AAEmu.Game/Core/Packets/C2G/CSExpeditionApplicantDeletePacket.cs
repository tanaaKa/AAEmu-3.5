using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// A player takes an application back
/// </summary>
public class CSExpeditionApplicantDeletePacket() : GamePacket(CSOffsets.CSExpeditionApplicantDeletePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var expeditionId = stream.ReadUInt32();

        Logger.Debug($"ExpeditionApplicantDelete, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.Withdraw(Connection.ActiveChar, expeditionId);
    }
}
