using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Sent when the window of the resident board opens
/// </summary>
public class CSGetResidentDescPacket() : GamePacket(CSOffsets.CSGetResidentDescPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var zoneGroupId = stream.ReadUInt16();
        var characterId = stream.ReadUInt32();

        Logger.Debug($"[RESIDENT] description of zone group {zoneGroupId} for {characterId}");
        ResidentManager.Instance.SendDescription(Connection.ActiveChar, zoneGroupId);
    }
}
