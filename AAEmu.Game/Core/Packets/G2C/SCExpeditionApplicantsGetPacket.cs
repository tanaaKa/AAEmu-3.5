using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The applicants of a guild. The client always reads all rows.
/// </summary>
public class SCExpeditionApplicantsGetPacket(uint expeditionId, IReadOnlyList<ExpeditionApplication> applications) : GamePacket(SCOffsets.SCExpeditionApplicantsGetPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((uint)applications.Count);
        stream.Write((uint)Math.Min(applications.Count, ExpeditionBoardRules.ApplicantRows));
        for (var i = 0; i < ExpeditionBoardRules.ApplicantRows; i++)
        {
            var row = i < applications.Count ? applications[i] : ExpeditionApplication.Empty;
            stream.Write(row.CharacterId);
            stream.Write(row.Name);
            stream.Write(row.Level);
            stream.Write(row.HeirLevel);
            stream.Write(row.CharacterId == 0 ? 0 : expeditionId);
            stream.Write(row.Memo);
            stream.Write(row.AppliedAt);
        }
        return stream;
    }
}
