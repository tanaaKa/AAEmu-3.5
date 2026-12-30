using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// One page of the recruitment board. The client always reads all rows of a page.
/// </summary>
public class SCExpeditionRecruitmentsGetPacket(int total, int page, IReadOnlyList<ExpeditionBoardRow> rows, int applications) : GamePacket(SCOffsets.SCExpeditionRecruitmentsGetPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((uint)total);
        stream.Write((uint)page);
        stream.Write((uint)rows.Count);
        for (var i = 0; i < ExpeditionBoardRules.PageRows; i++)
        {
            var row = i < rows.Count ? rows[i] : ExpeditionBoardRow.Empty;
            stream.Write(row.ExpeditionId);
            stream.Write(row.Name);
            stream.Write(row.Level);
            stream.Write(row.OwnerName);
            stream.Write(row.Introduction);
            stream.Write(row.CreatedAt);
            stream.Write(row.ExpiresAt);
            stream.Write(row.Interest);
            stream.Write((uint)row.MemberCount);
            stream.Write(row.HasApplied);
        }
        stream.Write((byte)applications);
        return stream;
    }
}
