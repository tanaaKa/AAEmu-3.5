using System.Reflection;

using AAEmu.Game.Models.Game.AI.v2.AiCharacters;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Physics.Static;

namespace AAEmu.UnitTests.Game.NPChar;

public sealed class WalkerCollisionScopeTests
{
    [Test]
    public async Task AppliesWalkerCollision_EnabledDuringChase_DisabledOnPatrol()
    {
        if (!WalkerCollision.Enabled)
            return;

        var npc = new Npc { Hp = 1 };
        npc.Ai = new DefaultAiCharacter { Owner = npc };

        npc.Ai.CombatApproachMoving = true;
        npc.IsInPatrol = false;
        await Assert.That(npc.AppliesWalkerCollision()).IsTrue();

        npc.IsInPatrol = true;
        await Assert.That(npc.AppliesWalkerCollision()).IsFalse();
        await Assert.That(npc.IsWalkerStuck()).IsFalse();
    }

    [Test]
    [Arguments(500, false)]
    [Arguments(1500, true)]
    public async Task SqueezePastWall_LetsGoOnlyAfterTheMonsterWasHeld(int heldMs, bool expected)
    {
        if (!WalkerCollision.Enabled)
            return;

        var npc = new Npc { Hp = 1 };
        npc.RecordWalkerStep(true, 0f, 0.5f);
        typeof(Npc).GetField("_walkerBlockedSinceUtc", BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(npc, DateTime.UtcNow.AddMilliseconds(-heldMs));

        await Assert.That(npc.SqueezePastWall()).IsEqualTo(expected);
        await Assert.That(npc.AppliesWalkerCollision()).IsEqualTo(!expected);
        await Assert.That(npc.SqueezePastWall()).IsFalse();
    }

    [Test]
    public async Task AppliesWalkerCollision_DisabledOnPlannedReturnHome()
    {
        if (!WalkerCollision.Enabled)
            return;

        var npc = new Npc { Hp = 1 };
        npc.Ai = new DefaultAiCharacter { Owner = npc };
        npc.ReturningOnPlannedRoute = true;
        npc.IsInPatrol = false;
        await Assert.That(npc.AppliesWalkerCollision()).IsFalse();
    }

    [Test]
    public async Task AppliesWalkerCollision_EnabledForRoamWhenGlobalOn()
    {
        if (!WalkerCollision.Enabled)
            return;

        var npc = new Npc { Hp = 1 };
        npc.Ai = new DefaultAiCharacter { Owner = npc };
        npc.IsInPatrol = false;
        npc.Ai.CombatApproachMoving = false;
        await Assert.That(npc.AppliesWalkerCollision()).IsTrue();
    }
}