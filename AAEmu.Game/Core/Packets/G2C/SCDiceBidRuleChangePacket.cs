using AAEmu.Commons.Network;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Team;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCDiceBidRuleChangePacket(uint teamId, uint memberId, DiceBidRuleKind rule)
    : GamePacket(SCOffsets.SCDiceBidRuleChangePacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(teamId);
        stream.Write(memberId);
        stream.Write((sbyte)rule);
        return stream;
    }
}
