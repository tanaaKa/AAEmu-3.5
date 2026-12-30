using System.Collections.Concurrent;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Indun;
using AAEmu.Game.Models.Game.Indun.Actions;
using AAEmu.Game.Models.Game.Indun.Events;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Transform;
using AAEmu.Game.Models.Game.World.Xml;

namespace AAEmu.UnitTests.Game.Models.Game.Indun;

/// <summary>Scripts and data that carry a party from the entrance of a dungeon to its last boss</summary>
[NotInParallel]
public class DungeonScriptTests
{
    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];

    [After(Test)]
    public void TearDown()
    {
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
    }

    [Test]
    public async Task AddBossScript_TwoDoors_OpensThemOneAfterTheOther()
    {
        var data = new IndunGameData();
        data.AddBossScript(new DungeonBossScript { ZoneGroupId = 89, NpcId = 16108, Opens = [new() { DoodadId = 1, Phase = 10 }, new() { DoodadId = 2, Phase = 20 }] });

        var killed = data.GetIndunEvents(89).OfType<IndunEventNpcKilleds>().Single();
        var first = (IndunActionChangeDoodadPhases)data.GetIndunActionById(killed.StartActionId);
        var second = (IndunActionChangeDoodadPhases)data.GetIndunActionById(first.NextActionId);

        await Assert.That(killed.NpcId).IsEqualTo(16108u);
        await Assert.That((first.DoodadAlmightyId, first.DoodadFuncGroupId)).IsEqualTo((1u, 10u));
        await Assert.That((second.DoodadAlmightyId, second.DoodadFuncGroupId, second.NextActionId)).IsEqualTo((2u, 20u, 0u));
    }

    [Test]
    public async Task AddSkillsOf_OwnDeathSkill_KeepsItAndLearnsTheRest()
    {
        var data = new NpcGameData();
        var skills = (Dictionary<uint, List<NpcSkill>>)typeof(NpcGameData)
            .GetProperty("SkillsForNpc", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(data)!;
        skills[1] = [new NpcSkill { SkillId = 100, SkillUseCondition = SkillUseConditionKind.InCombat }, new NpcSkill { SkillId = 101, SkillUseCondition = SkillUseConditionKind.OnDeath }];
        skills[2] = [new NpcSkill { SkillId = 200, SkillUseCondition = SkillUseConditionKind.OnDeath }];

        data.AddSkillsOf(2, 1);
        data.AddSkillsOf(3, 1);

        await Assert.That(skills[2].Select(skill => skill.SkillId)).IsEquivalentTo([200u, 100u]);
        await Assert.That(skills[3].Select(skill => skill.SkillId)).IsEquivalentTo([100u, 101u]);
        await Assert.That(skills[1].Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(0f, 0f, false)] // Heart of Ayanad has no arrival in any version of the files
    [Arguments(344f, 379f, true)]
    public async Task HasArrivalPlace_OnlyWithCoordinates(float x, float y, bool expected)
    {
        var zone = new XmlWorldZone { Id = 278, SpawnPosition = new WorldSpawnPosition { X = x, Y = y } };
        var template = new WorldTemplate { XmlWorldZones = new ConcurrentDictionary<uint, XmlWorldZone> { [278] = zone } };

        await Assert.That(IndunManager.HasArrivalPlace(template, 278)).IsEqualTo(expected);
    }

    [Test]
    public async Task GetRoomDoodad_ObjectComesAfterTheEvents_IsFound()
    {
        var data = new IndunGameData();
        typeof(IndunGameData).GetField("_indunRooms", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(data, new Dictionary<uint, IndunRoom> { [7] = new() { Id = 7, DoodadId = 7489 } });
        Install(data);
        var world = new WorldInstance(new WorldTemplate(), 0, true, 1);
        Install(new WorldManager(null, null, null, null, null));
        ((ConcurrentDictionary<uint, WorldInstance>)typeof(WorldManager).GetField("_worlds", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(WorldManager.Instance)!)[1] = world;
        var room = new IndunEventNoAliveChInRooms { RoomId = 7 };

        var before = room.GetRoomDoodad(world);
        var spirit = new Doodad { ObjId = 5, TemplateId = 7489, ParentWorld = world };
        world.AddObject(spirit);

        await Assert.That(before).IsNull();
        await Assert.That(room.GetRoomDoodad(world)).IsSameReferenceAs(spirit);
    }

    [Test]
    [Arguments(24686u, true)] // The book waits for the skill that reading it casts
    [Arguments(1u, false)]
    public async Task AnswersToOwnSkill_OnlyForTheSkillTheObjectWaitsFor(uint castSkill, bool expected)
    {
        var skills = new SkillManager(null, null);
        SetField(skills, "_skills", new Dictionary<uint, SkillTemplate>
        {
            [27183] = new() { Effects = [new SkillEffect { Template = new SpecialEffect { SpecialEffectTypeId = SpecialType.SkillUse, Value1 = (int)castSkill } }] }
        });
        Install(skills);
        var read = new DoodadFunc { GroupId = 20986, FuncId = 1, FuncType = nameof(DoodadFuncUse), SkillId = 27183, NextPhase = -1 };
        var hit = new DoodadFunc { GroupId = 20986, FuncId = 2, FuncType = nameof(DoodadFuncSkillHit), NextPhase = 20987 };
        var doodads = new DoodadManager(null, null, null, null, null);
        SetField(doodads, "_funcsByGroups", new Dictionary<uint, List<DoodadFunc>> { [20986] = [read, hit] });
        SetField(doodads, "_funcTemplates", new Dictionary<string, Dictionary<uint, DoodadFuncTemplate>>
        {
            [nameof(DoodadFuncUse)] = new() { [1] = new DoodadFuncUse() },
            [nameof(DoodadFuncSkillHit)] = new() { [2] = new DoodadFuncSkillHit { SkillId = 24686 } }
        });
        Install(doodads);

        await Assert.That(Doodad.AnswersToOwnSkill(read)).IsEqualTo(expected);
        await Assert.That(Doodad.AnswersToOwnSkill(new DoodadFunc { GroupId = 20986 })).IsFalse();
    }

    [Test]
    [Arguments(17260u, 1u)]
    [Arguments(17118u, 2u)] // The last boss of the Palace Cellar opens the exit with the second skill
    public async Task GetFunc_FindsTheHitThatWaitsForTheSkill(uint skillId, uint expected)
    {
        var doodads = new DoodadManager(null, null, null, null, null);
        SetField(doodads, "_funcsByGroups", new Dictionary<uint, List<DoodadFunc>>
        {
            [10846] = new List<uint> { 1, 2 }.ConvertAll(id => new DoodadFunc { GroupId = 10846, FuncId = id, FuncType = nameof(DoodadFuncSkillHit), NextPhase = 10034 })
        });
        SetField(doodads, "_funcTemplates", new Dictionary<string, Dictionary<uint, DoodadFuncTemplate>>
        {
            [nameof(DoodadFuncSkillHit)] = new() { [1] = new DoodadFuncSkillHit { SkillId = 17260 }, [2] = new DoodadFuncSkillHit { SkillId = 17118 } }
        });

        await Assert.That(doodads.GetFunc(10846, skillId).FuncId).IsEqualTo(expected);
    }

    [Test]
    public async Task ShippedFiles_AreReadable()
    {
        var monsters = DungeonDataFiles.LoadGreaterMonsters();
        var scripts = DungeonDataFiles.LoadBossScripts();

        await Assert.That(monsters.Count).IsGreaterThan(80);
        await Assert.That(monsters.Select(monster => monster.NpcId).Distinct().Count()).IsEqualTo(monsters.Count);
        await Assert.That(monsters.Where(monster => monster.NpcId == 0 || monster.UsesSkillsOf == 0 || monster.NpcId == monster.UsesSkillsOf)).IsEmpty();
        await Assert.That(scripts.Where(script => script.ZoneGroupId == 0 || script.NpcId == 0 || script.Opens.Count == 0)).IsEmpty();
        await Assert.That(scripts).IsNotEmpty();
        await Assert.That(DungeonDataFiles.LoadMonsterLoot().Where(loot => loot.NpcId == 0 || loot.LootPackId == 0)).IsEmpty();
    }

    private static void SetField<T>(T owner, string field, object value) =>
        typeof(T).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(owner, value);

    private void Install<T>(T instance) where T : class
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }
}
