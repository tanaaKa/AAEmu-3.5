using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The steward names the family
/// </summary>
public class CSFamilySetNamePacket() : GamePacket(CSOffsets.CSFamilySetNamePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var name = stream.ReadString();

        Logger.Debug($"FamilySetName, {Connection.ActiveChar?.Name}");
        FamilyManager.Instance.SetName(Connection.ActiveChar, name);
    }
}
