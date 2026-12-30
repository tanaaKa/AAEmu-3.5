using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// Asks for the finished wars of the own guild
/// </summary>
public class CSFactionGetExpeditionWarHistoryPacket() : GamePacket(CSOffsets.CSFactionGetExpeditionWarHistoryPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        // What it holds is unknown and not needed

        Logger.Debug($"FactionGetExpeditionWarHistory, {Connection.ActiveChar?.Name}");
        ExpeditionWars.Instance.SendHistory(Connection.ActiveChar);
    }
}
