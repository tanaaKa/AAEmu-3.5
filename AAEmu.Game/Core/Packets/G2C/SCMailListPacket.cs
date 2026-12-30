using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Mails;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// One mail of a list. The client files it under the list kind and drops it when that is wrong.
/// </summary>
public class SCMailListPacket(bool isSent, int total, MailHeader mail, MailBoxListKind kind) : GamePacket(SCOffsets.SCMailListPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(isSent);
        stream.Write(total);
        stream.Write(mail);
        stream.Write((byte)kind);
        return stream;
    }
}
