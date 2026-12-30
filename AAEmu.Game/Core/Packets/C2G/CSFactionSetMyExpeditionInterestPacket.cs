using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// The leader picks what the guild is interested in
/// </summary>
public class CSFactionSetMyExpeditionInterestPacket() : GamePacket(CSOffsets.CSFactionSetMyExpeditionInterestPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var expeditionId = stream.ReadUInt32();
        var interest = stream.ReadInt16();

        Logger.Debug($"FactionSetMyExpeditionInterest, {Connection.ActiveChar?.Name}");
        ExpeditionManager.SetInterest(Connection.ActiveChar, expeditionId, interest);
    }
}
