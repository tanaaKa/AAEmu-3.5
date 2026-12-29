using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The community centers of the world
/// </summary>
public class SCResidentInfoListPacket(IReadOnlyCollection<SCResidentInfoListPacket.Row> rows) : GamePacket(SCOffsets.SCResidentInfoListPacket, 5)
{
    public readonly record struct Row(ushort ZoneGroupId, int ZonePoints, long Money, uint Phase);

    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(rows.Count); // total
        stream.Write(rows.Count);
        stream.Write(true);       // final
        foreach (var row in rows)
        {
            stream.Write(row.ZoneGroupId);
            stream.Write(row.ZonePoints);
            stream.Write(row.Money);
            stream.Write(row.Phase);
        }

        return stream;
    }
}
