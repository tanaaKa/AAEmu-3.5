using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSICSGoodsListPacket() : GamePacket(CSOffsets.CSICSGoodsListPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var mainTabId = stream.ReadByte();
        var subTabId = stream.ReadByte();
        // One byte in 3.5, the bytes after it are padding with random content
        var page = stream.ReadByte();

        CashShopManager.Instance.SendICSPage(Connection, mainTabId, subTabId, page);
    }
}
