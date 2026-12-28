using System.Numerics;
using AAEmu.Game.Models.Game.Indun;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models.Game.Indun;

public class DungeonKillsTests
{
    [Test]
    [Arguments(NpcGradeType.BossA, false, false, true)]
    [Arguments(NpcGradeType.BossC, false, false, true)]
    [Arguments(NpcGradeType.BossS, false, false, true)]
    [Arguments(NpcGradeType.Elite, false, false, false)]
    [Arguments(NpcGradeType.Strong, false, false, false)]
    [Arguments(NpcGradeType.Elite, true, false, true)]
    [Arguments(NpcGradeType.Strong, false, true, true)]
    public async Task StaysDead_BossesSavedAndMarked_OthersComeBack(NpcGradeType grade, bool saved, bool marked, bool expected)
    {
        await Assert.That(DungeonKills.StaysDead(grade, saved, marked)).IsEqualTo(expected);
    }

    [Test]
    public async Task Contains_SameNpcAtAnotherPlace_IsStillAlive()
    {
        var kills = new DungeonKills();
        kills.Remember(12188, new Vector3(611.3f, 642.1f, 140));

        await Assert.That(kills.Contains(12188, new Vector3(611.3f, 642.1f, 140))).IsTrue();
        await Assert.That(kills.Contains(12188, new Vector3(594.7f, 332.2f, 167.5f))).IsFalse();
        await Assert.That(kills.Contains(11572, new Vector3(611.3f, 642.1f, 140))).IsFalse();
    }
}
