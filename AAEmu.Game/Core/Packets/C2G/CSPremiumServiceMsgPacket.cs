using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSPremiumServiceMsgPacket() : GamePacket(CSOffsets.CSPremiumServiceMsgPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var stage = stream.ReadInt32();
        Logger.Info("PremiumServieceMsg, stage {0}", stage);
        Connection.SendPacket(new SCAccountWarnedPacket(2, "Premium ..."));
        // The client asks for its Patron status with this packet
        Connection.SendPacket(new SCAccountInfoPacket(Connection.Payment));
    }
}
