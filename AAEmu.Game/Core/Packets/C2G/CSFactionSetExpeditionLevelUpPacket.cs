using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSFactionSetExpeditionLevelUpPacket() : GamePacket(CSOffsets.CSFactionSetExpeditionLevelUpPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // The guild follows from the character so the content is not needed
        Connection.ActiveChar?.Expedition?.HandInRibbon(Connection.ActiveChar);
    }
}
