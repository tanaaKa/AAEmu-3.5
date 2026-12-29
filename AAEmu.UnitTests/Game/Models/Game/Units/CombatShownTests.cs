using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Units;

public class CombatShownTests
{
    [Test]
    public async Task EndCombatShownByDamage_HitAfterTheFight_TellsTheClients()
    {
        var character = new RecordedCharacter();

        DamageEffect.EndCombatShownByDamage(new Npc(), character);

        await Assert.That(character.Cleared).IsEqualTo(1);
    }

    [Test]
    public async Task EndCombatShownByDamage_LastBlow_TellsTheClientsOfTheAttacker()
    {
        var attacker = new RecordedCharacter();

        DamageEffect.EndCombatShownByDamage(attacker, new Npc());

        await Assert.That(attacker.Cleared).IsEqualTo(1);
    }

    [Test]
    public async Task EndCombatShownByDamage_DuringAFightOrDuel_SendsNothing()
    {
        var fighter = new RecordedCharacter { IsInBattle = true };
        var duelist = new RecordedCharacter { IsInDuel = true };

        DamageEffect.EndCombatShownByDamage(fighter, duelist);

        await Assert.That(fighter.Cleared + duelist.Cleared).IsEqualTo(0);
    }

    [Test]
    public async Task EndCombatShownByDamage_DamageInAPacketList_FollowsInTheSameList()
    {
        var character = new RecordedCharacter();
        var packets = new CompressedGamePackets();

        DamageEffect.EndCombatShownByDamage(character, character, packets);

        await Assert.That(character.Cleared).IsEqualTo(0);
        await Assert.That(packets.Packets.Count(packet => packet is SCCombatClearedPacket)).IsEqualTo(1);
    }

    private sealed class RecordedCharacter() : Character(new UnitCustomModelParams())
    {
        public int Cleared { get; private set; }

        public override void BroadcastPacket(GamePacket packet, bool self)
        {
            if (packet is SCCombatClearedPacket)
                Cleared++;
        }
    }
}
