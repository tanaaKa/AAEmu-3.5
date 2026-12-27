using System.Numerics;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotStandstillTests
{
    [Test]
    [Arguments(0f, 5L, 5L, false)]
    [Arguments(79f, 5L, 5L, false)]
    [Arguments(81f, 5L, 5L, true)]
    [Arguments(0f, 5L, 6L, true)]
    [Arguments(0f, 5L, 4L, true)]
    public async Task GotSomewhere_WayAndResults_TellsWhetherTheBotIsHeldUp(float way, long before, long after, bool expected)
    {
        var from = new Vector3(1000, 2000, 100);

        await Assert.That(BotStandstill.GotSomewhere(from, new Vector3(1000 + way, 2000, 100), before, after)).IsEqualTo(expected);
    }

    [Test]
    public async Task GotSomewhere_OnlyFellDown_IsStillHeldUp()
    {
        await Assert.That(BotStandstill.GotSomewhere(new Vector3(0, 0, 500), new Vector3(0, 0, 100), 1, 1)).IsFalse();
    }
}

public class BotStalemateTests
{
    [Test]
    [Arguments(0f, 32f, true)]
    [Arguments(2.9f, 83.6f, true)]
    [Arguments(2f, -40f, true)]
    [Arguments(0f, 14f, false)]
    [Arguments(40f, 50f, false)]
    [Arguments(5f, -10f, false)]
    public async Task IsOverhead_DistanceAndHeight_TellsWhetherNoPathLeadsThere(float distance, float height, bool expected)
    {
        await Assert.That(BotStalemate.IsOverhead(distance, height)).IsEqualTo(expected);
    }

    [Test]
    public async Task GivesUp_EnemyThatHealsAfterEveryHit_EndsTheFight()
    {
        var stalemate = new BotStalemate(new Bot("Tester", 10, 1_900_000_000));
        var npc = new Npc { ObjId = 1, Transform = null, Hp = 100 };
        var now = new DateTime(2026, 1, 1);
        stalemate.GivesUp(npc, now);
        npc.Hp = 95;
        var hurt = stalemate.GivesUp(npc, now.AddSeconds(1));
        for (var second = 2; second < 60; second++)
        {
            npc.Hp = second % 2 == 0 ? 100 : 95;
            await Assert.That(stalemate.GivesUp(npc, now.AddSeconds(second))).IsFalse();
        }

        await Assert.That(hurt).IsFalse();
        await Assert.That(stalemate.Avoids(npc, now.AddSeconds(60))).IsFalse();
        await Assert.That(stalemate.GivesUp(npc, now.AddSeconds(62))).IsTrue();
        await Assert.That(stalemate.Avoids(npc, now.AddSeconds(63))).IsTrue();
        await Assert.That(stalemate.Avoids(npc, now.AddMinutes(12))).IsFalse();
    }

    [Test]
    [Arguments(100, 900, 60, false)]
    [Arguments(100, 1100, 60, true)]
    [Arguments(0, 500, 60, true)]
    [Arguments(-50, 500, 60, false)]
    [Arguments(8000, 10_135_230, 60, true)]
    public async Task IsHopeless_PaceOfTheFight_TellsWhetherItTakesTooLong(int lost, int left, int seconds, bool expected)
    {
        await Assert.That(BotStalemate.IsHopeless(lost, left, TimeSpan.FromSeconds(seconds))).IsEqualTo(expected);
    }

    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task GivesUp_BossThatHardlyGetsWeaker_OnlyAPartyThatCameForItGoesOn(bool isPatient, bool expected)
    {
        var stalemate = new BotStalemate(new Bot("Tester", 10, 1_900_000_000));
        var npc = new Npc { ObjId = 1, Transform = null, Hp = 10_000_000 };
        var now = new DateTime(2026, 1, 1);
        var gaveUp = false;

        for (var second = 0; second <= 65; second++)
        {
            npc.Hp -= 150;
            gaveUp |= stalemate.GivesUp(npc, now.AddSeconds(second), isPatient);
        }

        await Assert.That(gaveUp).IsEqualTo(expected);
    }

    [Test]
    public async Task GivesUp_EnemyThatGetsWeaker_GoesOn()
    {
        var stalemate = new BotStalemate(new Bot("Tester", 10, 1_900_000_000));
        var npc = new Npc { ObjId = 1, Transform = null, Hp = 1000 };
        var now = new DateTime(2026, 1, 1);

        for (var step = 0; step < 11; step++)
        {
            npc.Hp -= 90;
            await Assert.That(stalemate.GivesUp(npc, now.AddSeconds(step * 50))).IsFalse();
        }
    }
}
