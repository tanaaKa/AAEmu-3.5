using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Mails;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCMailListEndPacket(MailBoxListKind kind, CountUnreadMail count) : GamePacket(SCOffsets.SCMailListEndPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((byte)kind);
        stream.Write(count);
        return stream;
    }
}
