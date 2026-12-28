using AAEmu.Commons.Network;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Char;

namespace AAEmu.Game.Core.Packets.G2C;

public class SCCharacterGamePointsPacket(Character character) : GamePacket(SCOffsets.SCCharacterGamePointsPacket, 5)
{
    public override PacketStream Write(PacketStream stream)
    {
        stream.Write(character.HonorPoint);
        stream.Write(character.VocationPoint);
        stream.Write(character.Expedition?.GetMember(character.Id)?.ContributionPoint ?? 0);

        for (var kind = 3; kind < 14; kind++)
            stream.Write(kind == (int)GamePointKind.Leadership ? character.LeadershipPoint : 0);
        return stream;
    }
}
