using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.C2G;

/// <summary>
/// A guild member calls others with a Guild Flare
/// </summary>
public class CSExpeditionSummonPacket() : GamePacket(CSOffsets.CSExpeditionSummonPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var count = stream.ReadInt32();
        if (count is < 1 or > ExpeditionSummons.MaxNames)
            return;
        var names = new string[count];
        for (var i = 0; i < count; i++)
            names[i] = stream.ReadString();

        Logger.Debug($"ExpeditionSummon, {Connection.ActiveChar?.Name}");
        ExpeditionSummons.Instance.Request(Connection.ActiveChar, names);
    }
}
