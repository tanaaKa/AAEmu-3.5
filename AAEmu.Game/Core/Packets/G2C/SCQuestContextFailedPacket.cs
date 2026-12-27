using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Quests.Static;

namespace AAEmu.Game.Core.Packets.G2C;

/// <summary>
/// Refuses a quest that the player asked for. The client keeps its quest window locked until it gets an answer.
/// </summary>
public class SCQuestContextFailedPacket(uint questId, QuestStatusFailed reason)
    : GamePacket(SCOffsets.SCQuestContextFailedPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(questId);
        stream.Write((byte)reason);
        return stream;
    }
}
