using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Expeditions;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Score of a guild war as one of the two guilds sees it
/// </summary>
public class SCExpeditionWarKillScorePacket(ExpeditionWarScore score) : GamePacket(SCOffsets.SCExpeditionWarKillScorePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(score.RemainingMs);
        stream.Write(score.OwnKills);
        stream.Write(score.EnemyKills);
        for (var i = 0; i < ExpeditionWarScore.OwnRows; i++)
        {
            var killer = i < score.Own.Count ? score.Own[i] : null;
            stream.Write(killer?.CharacterId ?? 0);
            stream.Write(killer?.Kills ?? (ushort)0);
        }
        
        stream.Write((byte)score.Enemy.Count);
        foreach (var killer in score.Enemy)
        {
            stream.Write(killer.CharacterId);
            stream.Write(killer.Name);
            stream.Write(killer.Kills);
            foreach (var ability in killer.Abilities)
                stream.Write(ability);
        }
        return stream;
    }
}
