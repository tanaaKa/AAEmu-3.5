using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Asks a guild member to come
/// </summary>
public class SCExpeditionSummonSuggestPacket(string summonerName, uint zoneId, float x, float y, float z) : GamePacket(SCOffsets.SCExpeditionSummonSuggestPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(summonerName);
        stream.Write(zoneId);
        stream.Write(x);
        stream.Write(y);
        stream.Write(z);
        return stream;
    }
}
