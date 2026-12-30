using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Answer of a guild member who is called
/// </summary>
public class CSExpeditionSummonReplyPacket() : GamePacket(CSOffsets.CSExpeditionSummonReplyPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var accepted = stream.ReadBoolean();
        var summonerName = stream.ReadString();

        Logger.Debug($"ExpeditionSummonReply, {Connection.ActiveChar?.Name}");
        ExpeditionSummons.Instance.Reply(Connection.ActiveChar, accepted, summonerName);
    }
}
