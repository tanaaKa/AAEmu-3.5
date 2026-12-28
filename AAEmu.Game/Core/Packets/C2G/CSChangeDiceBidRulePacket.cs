using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Team;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSChangeDiceBidRulePacket() : GamePacket(CSOffsets.CSChangeDiceBidRulePacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var teamId = stream.ReadUInt32();
        var memberId = stream.ReadUInt32();
        var rule = (DiceBidRuleKind)stream.ReadSByte();
        // The client adds whether it changed the rule because the player is idle

        TeamManager.Instance.ChangeDiceBidRule(Connection.ActiveChar, teamId, memberId, rule);
    }
}
