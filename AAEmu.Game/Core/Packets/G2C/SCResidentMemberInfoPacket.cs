using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// A page of the resident list
/// </summary>
public class SCResidentMemberInfoPacket(ushort zoneGroupId, int total, IReadOnlyCollection<SCResidentMemberInfoPacket.Row> rows)
    : GamePacket(SCOffsets.SCResidentMemberInfoPacket, 5)
{
    public readonly record struct Row(int Points, uint CharacterId, string Name, byte Level, uint Family, bool IsOnline, bool IsInParty);

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(zoneGroupId);
        stream.Write(total);
        stream.Write(rows.Count);
        stream.Write(true); // final
        foreach (var row in rows)
        {
            stream.Write(row.Points);
            stream.Write(row.CharacterId);
            stream.Write(row.Name);
            stream.Write(row.Level);
            stream.Write(row.Family);
            stream.Write(row.IsOnline);
            stream.Write(row.IsInParty);
        }

        return stream;
    }
}
