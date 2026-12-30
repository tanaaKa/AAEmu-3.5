using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game.Skills;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSSwapAbilityPacket() : GamePacket(CSOffsets.CSSwapAbilityPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var objId = stream.ReadBc();
        var oldAbilityId = stream.ReadByte();
        var abilityId = stream.ReadByte();
        var auap = stream.ReadBoolean();

        var character = Connection.ActiveChar;
        character?.Abilities.TrySwap((AbilityType)oldAbilityId, (AbilityType)abilityId, BotManager.IsBot(character));
    }
}
