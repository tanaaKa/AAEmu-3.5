using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Models.Game.NPChar;

/// <summary>Covers what clients are told about a monster that walks or stands</summary>
[NotInParallel]
public class NpcStandingTests
{
    [Test]
    [Arguments(0.7f, 0.1f, 7000f)]
    [Arguments(0.2f, 0.1f, 2000f)]
    [Arguments(0.7f, 0f, 4000f)]
    [Arguments(50f, 0.1f, 4000f)]
    public async Task RealSpeed_IsThatOfTheStep(float step, float seconds, float expected)
    {
        await Assert.That(Npc.RealSpeed(step, seconds, 4000f)).IsEqualTo(expected).Within(1f);
    }

    [Test]
    public async Task RealSpeed_StepAgainstAWall_StaysNothing()
    {
        await Assert.That(Npc.RealSpeed(0.01f, 0.1f, 0f)).IsEqualTo(0f);
    }

    [Test]
    [Arguments(GameStanceType.Combat, true, MoveTypeActorFlags.StandingOnSolid)]
    [Arguments(GameStanceType.Relaxed, true, MoveTypeActorFlags.StandingOnSolid)]
    [Arguments(GameStanceType.Fly, true, MoveTypeActorFlags.None)]
    [Arguments(GameStanceType.Swim, true, MoveTypeActorFlags.None)]
    [Arguments(GameStanceType.Combat, false, MoveTypeActorFlags.None)]
    public async Task StandingFlags_OnlyOnTheGround(GameStanceType stance, bool fixes, MoveTypeActorFlags expected)
    {
        var world = AppConfiguration.Instance.World;
        var had = world.NpcMovePacketFixes;
        try
        {
            world.NpcMovePacketFixes = fixes;
            await Assert.That(Npc.StandingFlags(stance)).IsEqualTo(expected);
        }
        finally
        {
            world.NpcMovePacketFixes = had;
        }
    }

    [Test]
    [Arguments((sbyte)10, (sbyte)13, 3)]
    [Arguments((sbyte)127, (sbyte)-127, 2)]
    [Arguments((sbyte)0, (sbyte)64, 64)]
    public async Task TurnBetween_TakesTheShortWay(sbyte a, sbyte b, int expected)
    {
        await Assert.That(Npc.TurnBetween(a, b)).IsEqualTo(expected);
    }
}
