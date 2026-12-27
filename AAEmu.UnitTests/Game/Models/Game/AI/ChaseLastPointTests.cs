using System.Numerics;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.AI.AStar;
using AAEmu.Game.Models.Game.AI.v2.AiCharacters;
using AAEmu.Game.Models.Game.AI.v2.Behaviors;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.UnitTests.Game.Models.Game.AI;

/// <summary>Covers the end of a chase, when an NPC stands on the last point of its route</summary>
[NotInParallel]
public class ChaseLastPointTests
{
    private static readonly FieldInfo s_skillManagerInstance =
        typeof(Singleton<SkillManager>).GetField("s_instance", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly FieldInfo s_modelManagerInstance =
        typeof(Singleton<ModelManager>).GetField("s_instance", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly FieldInfo s_worldManagerInstance =
        typeof(Singleton<WorldManager>).GetField("s_instance", BindingFlags.NonPublic | BindingFlags.Static)!;

    [Test]
    public async Task MoveInRange_StandingOnTheLastPathPoint_StopsWithoutAnError()
    {
        var world = AppConfiguration.Instance.World;
        var hadGeoData = world.GeoDataMode;
        var hadSkills = s_skillManagerInstance.GetValue(null);
        var hadModels = s_modelManagerInstance.GetValue(null);
        var hadWorlds = s_worldManagerInstance.GetValue(null);
        try
        {
            world.GeoDataMode = true;
            var skills = new SkillManager(null, null);
            typeof(SkillManager).GetField("_taggedBuffs", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(skills, new Dictionary<uint, List<uint>>());
            s_skillManagerInstance.SetValue(null, skills);
            var models = new ModelManager();
            typeof(ModelManager).GetField("_modelTypes", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(models, new Dictionary<uint, ModelType>());
            s_modelManagerInstance.SetValue(null, models);
            s_worldManagerInstance.SetValue(null, new WorldManager(null, null, null, null, null));

            var position = new Vector3(100f, 100f, 10f);
            var target = new Npc { Hp = 1 };
            target.Transform.Local.SetPosition(position);

            var npc = new Npc { Hp = 1, Template = new NpcTemplate { AttackStartRangeScale = 4f } };
            npc.Transform.Local.SetPosition(position);
            npc.Ai = new DefaultAiCharacter { Owner = npc, PathNode = new PathNode() };
            npc.Ai.PathNode.FoundPath.Enqueue(position);

            // A chase planned just now keeps its route
            npc.Ai.CombatApproachMoving = true;
            npc.Ai.LastChasePlanUtc = DateTime.UtcNow.AddMinutes(1);

            new ChasingBehavior { Ai = npc.Ai }.MoveInRange(target, TimeSpan.FromMilliseconds(100));

            await Assert.That(npc.Ai.PathNode.FoundPath.Count).IsEqualTo(0);
            await Assert.That(npc.Ai.CombatApproachMoving).IsFalse();
        }
        finally
        {
            world.GeoDataMode = hadGeoData;
            s_skillManagerInstance.SetValue(null, hadSkills);
            s_modelManagerInstance.SetValue(null, hadModels);
            s_worldManagerInstance.SetValue(null, hadWorlds);
        }
    }

    private sealed class ChasingBehavior : BaseCombatBehavior
    {
        public override void Enter()
        {
        }

        public override void Tick(TimeSpan delta)
        {
        }

        public override void Exit()
        {
        }
    }
}
