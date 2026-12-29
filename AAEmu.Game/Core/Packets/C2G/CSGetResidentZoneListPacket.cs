using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks for the community centers of the world
/// </summary>
public class CSGetResidentZoneListPacket() : GamePacket(CSOffsets.CSGetResidentZoneListPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        ResidentManager.Instance.SendZones(Connection.ActiveChar);
    }
}
