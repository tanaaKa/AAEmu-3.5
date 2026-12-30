using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader writes the message of the guild
/// </summary>
public class CSFactionSetExpeditionMotdPacket() : GamePacket(CSOffsets.CSFactionSetExpeditionMotdPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var expeditionId = stream.ReadUInt32();
        var title = stream.ReadString();
        var content = stream.ReadString();

        Logger.Debug($"FactionSetExpeditionMotd, {Connection.ActiveChar?.Name}");
        ExpeditionManager.SetMessage(Connection.ActiveChar, expeditionId, title, content);
    }
}
