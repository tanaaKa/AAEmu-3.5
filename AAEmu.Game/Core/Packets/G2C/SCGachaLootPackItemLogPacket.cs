using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Items;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// The lines for the list of things that came out of crates. The layout is the one of clients 3.0 and 5.0.
/// </summary>
public class SCGachaLootPackItemLogPacket(IReadOnlyList<Item> items) : GamePacket(SCOffsets.SCGachaLootPackItemLogPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((byte)items.Count);
        foreach (var item in items)
        {
            stream.Write(item.TemplateId);
            stream.Write(item.Grade);
            stream.Write(item.Count);
        }

        return stream;
    }
}
