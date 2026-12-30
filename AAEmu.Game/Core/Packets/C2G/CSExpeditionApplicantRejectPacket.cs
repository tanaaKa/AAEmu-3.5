using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The guild turns applicants down
/// </summary>
public class CSExpeditionApplicantRejectPacket() : GamePacket(CSOffsets.CSExpeditionApplicantRejectPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var count = stream.ReadInt32();
        if (count is < 1 or > ExpeditionBoardRules.ApplicantRows)
            return;
        var characterIds = new uint[count];
        for (var i = 0; i < count; i++)
            characterIds[i] = stream.ReadUInt32();

        Logger.Debug($"ExpeditionApplicantReject, {Connection.ActiveChar?.Name}");
        ExpeditionBoard.Instance.Reject(Connection.ActiveChar, characterIds);
    }
}
