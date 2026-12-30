using System.Numerics;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.AI;
using AAEmu.Game.Models.Game.AI.AStar;
using AAEmu.Game.Models.Game.AI.v2.AiCharacters;
using AAEmu.Game.Models.Game.AI.v2.Behaviors.Common;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models.Game.AI;

/// <summary>Covers how a monster gets home after a fight</summary>
[NotInParallel]
public class ReturnHomeTests
{
    private static readonly Vector3 s_start = new(100f, 100f, 10f);
    private static readonly Vector3 s_home = new(120f, 100f, 10f);

    // Farther than a corner counts as reached and nearer than a step used to end
    private static readonly Vector3 s_corner = new(100.9f, 100f, 10f);

    [Test]
    [Arguments(true, true)]
    [Arguments(false, false)]
    public async Task Tick_CornerJustOutOfReach_IsWalkedTo(bool fixes, bool moves)
    {
        var npc = Return(fixes, 5, s_corner, s_home);

        await Assert.That(npc.Transform.Local.Position.X > s_start.X).IsEqualTo(moves);
    }

    [Test]
    public async Task Tick_CornerOnAnotherLevel_PutsItHome()
    {
        var npc = Return(true, 1, new Vector3(101f, 100f, 40f), s_home);

        await Assert.That(npc.Transform.Local.Position).IsEqualTo(s_home);
    }

    [Test]
    public async Task Tick_NothingMovesIt_PutsItHomeAfterAMoment()
    {
        var npc = Return(true, 1, seconds: 0, heldUp: true, s_corner, s_home);

        await Assert.That(npc.Transform.Local.Position).IsEqualTo(s_home);
    }

    [Test]
    public async Task IsOnOtherLevel_SlopeOrWrongHeight_IsNot()
    {
        await Assert.That(ReturnMovementRules.IsOnOtherLevel(s_start, s_start with { Z = 14f })).IsFalse();
        await Assert.That(ReturnMovementRules.IsOnOtherLevel(s_start, new Vector3(110f, 100f, 30f))).IsFalse();
        await Assert.That(ReturnMovementRules.IsOnOtherLevel(s_start, new Vector3(101f, 100f, -20f))).IsTrue();
    }

    private static Npc Return(bool fixes, int passes, params Vector3[] corners) => Return(fixes, passes, 0.1, false, corners);

    /// <summary>Lets a monster go home over the given corners</summary>
    private static Npc Return(bool fixes, int passes, double seconds, bool heldUp, params Vector3[] corners)
    {
        var world = AppConfiguration.Instance.World;
        var (hadFixes, hadGeoData, hadFloors) = (world.NpcReturnFixes, world.GeoDataMode, world.NpcStaysOnFloor);
        var skills = Field<SkillManager>();
        var models = Field<ModelManager>();
        var worlds = Field<WorldManager>();
        var had = (skills.GetValue(null), models.GetValue(null), worlds.GetValue(null));
        try
        {
            (world.NpcReturnFixes, world.GeoDataMode, world.NpcStaysOnFloor) = (fixes, false, false);
            var skillManager = new SkillManager(null, null);
            Set(skillManager, "_taggedBuffs", new Dictionary<uint, List<uint>>());
            skills.SetValue(null, skillManager);
            var modelManager = new ModelManager();
            Set(modelManager, "_modelTypes", new Dictionary<uint, ModelType>());
            models.SetValue(null, modelManager);
            worlds.SetValue(null, new WorldManager(null, null, null, null, null));

            var npc = new Npc { Hp = 1, Template = new NpcTemplate { Scale = 1f }, DisabledSetPosition = true };
            npc.Transform.Local.SetPosition(s_start);
            npc.Ai = new DefaultAiCharacter { Owner = npc, PathNode = new PathNode(), HomePosition = s_home, IdlePosition = s_home };
            foreach (var corner in corners)
                npc.Ai.PathNode.FoundPath.Enqueue(corner);
            npc.ReturningOnPlannedRoute = true;

            var behavior = new ReturnStateBehavior { Ai = npc.Ai };
            Set(behavior, "_enter", true);
            Set(behavior, "_timeoutTime", DateTime.UtcNow.AddMinutes(1));
            Set(behavior, "_progressFrom", s_start);
            Set(behavior, "_progressAt", heldUp ? DateTime.UtcNow.AddMilliseconds(-ReturnMovementRules.HeldUpMs) : DateTime.UtcNow);
            for (var i = 0; i < passes; i++)
                behavior.Tick(TimeSpan.FromSeconds(seconds));
            return npc;
        }
        finally
        {
            (world.NpcReturnFixes, world.GeoDataMode, world.NpcStaysOnFloor) = (hadFixes, hadGeoData, hadFloors);
            skills.SetValue(null, had.Item1);
            models.SetValue(null, had.Item2);
            worlds.SetValue(null, had.Item3);
        }
    }

    private static FieldInfo Field<T>() where T : class =>
        typeof(Singleton<T>).GetField("s_instance", BindingFlags.NonPublic | BindingFlags.Static)!;

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);
}
