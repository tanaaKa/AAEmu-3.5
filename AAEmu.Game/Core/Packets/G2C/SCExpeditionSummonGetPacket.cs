using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Tells the one who used a Guild Flare which members were called
/// </summary>
public class SCExpeditionSummonGetPacket(IReadOnlyList<uint> characterIds) : GamePacket(SCOffsets.SCExpeditionSummonGetPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(characterIds.Count);
        foreach (var characterId in characterIds)
            stream.Write(characterId);
        return stream;
    }
}
