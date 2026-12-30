using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// A player applies to a guild on the recruitment board
/// </summary>
public class CSExpeditionApplicantAddPacket() : GamePacket(CSOffsets.CSExpeditionApplicantAddPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var expeditionId = stream.ReadUInt32();
        var memo = stream.ReadString();

        Logger.Debug($"ExpeditionApplicantAdd, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.Apply(Connection.ActiveChar, expeditionId, memo);
    }
}
