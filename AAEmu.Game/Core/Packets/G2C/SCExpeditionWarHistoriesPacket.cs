using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Finished wars of a guild
/// </summary>
public class SCExpeditionWarHistoriesPacket(IReadOnlyList<ExpeditionWar> wars) : GamePacket(SCOffsets.SCExpeditionWarHistoriesPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write((uint)wars.Count);
        foreach (var war in wars)
        {
            stream.Write((uint)war.DeclarerId);
            stream.Write(war.DeclarerName);
            stream.Write((uint)war.DefenderId);
            stream.Write(war.DefenderName);
            stream.Write(war.DeclaredAt);
            stream.Write((uint)war.DeclarerKills);
            stream.Write((uint)war.DefenderKills);
        }
        return stream;
    }
}
