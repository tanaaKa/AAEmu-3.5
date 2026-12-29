using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSTakeAttachmentSequentially() : GamePacket(CSOffsets.CSTakeAttachmentSequentially, 5)
{
    public override void Read(PacketStream stream)
    {
        var mailId = stream.ReadInt64();
        Logger.Debug("TakeAttachmentSequentially, mailId: {0}", mailId);
        Connection.ActiveChar.Mails.GetAttached(mailId, true, true, true);
    }
}
