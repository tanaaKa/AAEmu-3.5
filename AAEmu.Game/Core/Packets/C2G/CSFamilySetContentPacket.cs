using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The steward writes the texts of the family
/// </summary>
public class CSFamilySetContentPacket() : GamePacket(CSOffsets.CSFamilySetContentPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var content1 = stream.ReadString();
        var content2 = stream.ReadString();

        Logger.Debug($"FamilySetContent, {Connection.ActiveChar?.Name}");
        FamilyManager.Instance.SetContent(Connection.ActiveChar, content1, content2);
    }
}
