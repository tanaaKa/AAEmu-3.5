using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSFactionCheckExpeditionExpNextDayPacket() : GamePacket(CSOffsets.CSFactionCheckExpeditionExpNextDayPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        ExpeditionManager.SendExpeditionDescription(Connection.ActiveChar);
    }
}
