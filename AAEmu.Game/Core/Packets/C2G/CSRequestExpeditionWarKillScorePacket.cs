using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks for the score of the running guild war
/// </summary>
public class CSRequestExpeditionWarKillScorePacket() : GamePacket(CSOffsets.CSRequestExpeditionWarKillScorePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // Empty struct

        Logger.Debug($"RequestExpeditionWarKillScore, {Connection.ActiveChar?.Name}");
        ExpeditionWars.Instance.SendScore(Connection.ActiveChar);
    }
}
