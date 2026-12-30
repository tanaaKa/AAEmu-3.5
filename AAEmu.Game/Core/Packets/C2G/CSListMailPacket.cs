using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Mails;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSListMailPacket() : GamePacket(CSOffsets.CSListMailPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // The first mail, the number of mails and two flags follow, the answer is always the whole list
        var kind = stream.LeftBytes > 0 ? (MailBoxListKind)stream.ReadByte() : MailBoxListKind.None;

        Connection.ActiveChar.Mails.OpenMailbox(kind);
    }
}
