using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Declares war on the guild of the targeted player
/// </summary>
public class CSDeclareExpeditionWarPacket() : GamePacket(CSOffsets.CSDeclareExpeditionWarPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var targetObjId = stream.ReadBc();
        var fee = stream.ReadUInt32();

        Logger.Debug($"DeclareExpeditionWar, {Connection.ActiveChar?.Name}");
        ExpeditionWars.Instance.Declare(Connection.ActiveChar, targetObjId, fee);
    }
}
