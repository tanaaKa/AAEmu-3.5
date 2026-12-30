using System.Collections.Concurrent;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.AI.v2.AiCharacters;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.NpcGroup;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.UnitTests.Game.Models.Game.AI;

/// <summary>Covers how many monsters of a room join when one of them is attacked</summary>
[NotInParallel]
public class NpcHelpCallTests
{
    private const float Spacing = 5f;
    private const int GroupId = 77;

    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];
    private readonly List<Npc> _room = [];
    private WorldInstance _world;
    private Npc _attacker;
    private int _lookInterval;
    private bool _staticGeometry;
    private bool _geoData;

    [Before(Test)]
    public void Setup()
    {
        var settings = AppConfiguration.Instance.World;
        _lookInterval = settings.NpcLookIntervalMs;
        settings.NpcLookIntervalMs = 0;
        _staticGeometry = settings.StaticGeometryEnabled;
        settings.StaticGeometryEnabled = false;
        _geoData = settings.GeoDataMode;
        settings.GeoDataMode = false;

        var skills = new SkillManager(null, null);
        SetField(skills, "_taggedBuffs", new Dictionary<uint, List<uint>>());
        Install(skills);
        var models = new ModelManager();
        SetField(models, "_modelTypes", new Dictionary<uint, ModelType>());
        Install(models);
        var groups = new NpcGroupGameData();
        SetField(groups, "_npcGroups", new ConcurrentDictionary<int, NpcGroup> { [GroupId] = new() { Id = GroupId, AggroRuleId = 1 } });
        Install(groups);

        const int regionCount = WorldManager.SECTORS_PER_CELL;
        var template = new WorldTemplate { CellX = 1, CellY = 1, ZoneKeyByRegions = new uint[regionCount, regionCount] };
        _world = new WorldInstance(template, 0, true, 1) { Regions = new Region[regionCount, regionCount] };
        var worlds = new WorldManager(null, null, null, null, null);
        SetField(worlds, "_worlds", new ConcurrentDictionary<uint, WorldInstance> { [_world.Id] = _world });
        Install(worlds);

        // Ten monsters in a row, each hears six meters far and stands five meters from the next one
        for (var i = 0; i < 10; i++)
            _room.Add(Place((uint)(100 + i), 8f + i * Spacing, 30f));
        _attacker = Place(200, 8f + 5 * Spacing, 33f, false);
    }

    [After(Test)]
    public void TearDown()
    {
        AppConfiguration.Instance.World.NpcLookIntervalMs = _lookInterval;
        AppConfiguration.Instance.World.NpcHelpStaysInGroup = true;
        AppConfiguration.Instance.World.StaticGeometryEnabled = _staticGeometry;
        AppConfiguration.Instance.World.GeoDataMode = _geoData;
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
    }

    [Test]
    [Arguments(true, 3)]
    [Arguments(false, 10)]
    public async Task AttackingOneMonster_JoinsItsNeighborsAndNotTheRoom(bool staysInGroup, int expected)
    {
        AppConfiguration.Instance.World.NpcHelpStaysInGroup = staysInGroup;

        Attack(_room[5]);
        Fight(12);

        await Assert.That(Fighting()).IsEqualTo(expected);
    }

    [Test]
    public async Task AttackingAHelperAsWell_DoesNotBringMore()
    {
        Attack(_room[5]);
        Fight(1);
        Attack(_room[6]);
        Fight(12);

        await Assert.That(Fighting()).IsEqualTo(3);
    }

    [Test]
    [Arguments(true, 3)]
    [Arguments(false, 6)]
    public async Task ChaseThroughTheRoom_DoesNotTakeAlongWhoeverItPasses(bool staysInGroup, int expected)
    {
        AppConfiguration.Instance.World.NpcHelpStaysInGroup = staysInGroup;
        Attack(_room[5]);
        Fight(1);
        if (!staysInGroup)
            foreach (var helper in new[] { _room[4], _room[6] })
                helper.Ai._nextHelpCall = DateTime.MaxValue;

        for (var x = 6; x < 9; x++)
        {
            _room[5].Transform.Local.SetPosition(8f + x * Spacing, 30f, 100f);
            Fight(1, _room[5]);
        }

        await Assert.That(Fighting()).IsEqualTo(expected);
    }

    [Test]
    public async Task SpawnedGroup_PassesTheCallOnToItsMembersOnly()
    {
        var spawner = new NpcSpawner
        {
            Template = new NpcSpawnerTemplate { Npcs = [new NpcSpawnerNpc { MemberId = GroupId, MemberType = "NpcGroup" }] }
        };
        foreach (var member in _room[5..9])
        {
            member.Spawner = spawner;
            member.GroupSpawnToken = 9;
        }

        Attack(_room[5]);
        Fight(12);

        // Four members and the neighbor of the attacked one
        await Assert.That(Fighting()).IsEqualTo(5);
        await Assert.That(_room[9].IsInBattle).IsFalse();
    }

    [Test]
    public async Task HelperThatHasNotReactedYet_DoesNotCallEither()
    {
        // Patrols do not enter the fight at the moment they are called
        _room[6].Ai.GoToIdle();

        Attack(_room[5]);
        Fight(1);
        _room[6].Ai.GetCurrentBehavior().UpdateAggroHelp(_attacker);

        await Assert.That(_room[6].AggroTable.IsEmpty).IsFalse();
        await Assert.That(_room[7].AggroTable.IsEmpty).IsTrue();
    }

    [Test]
    public async Task HelperOfTheLastFight_CallsWhenItIsAttackedLater()
    {
        Attack(_room[5]);
        Fight(1);
        await Assert.That(_room[6].Ai.CameToHelp).IsTrue();

        foreach (var npc in _room)
        {
            npc.AggroTable.Clear();
            npc.IsInBattle = false;
            npc.Ai.GoToDefaultBehavior();
            // Whoever follows somebody also runs without players nearby
            npc.Ai.AiFollowUnitObj = _attacker;
            npc.Ai.Tick(TimeSpan.Zero);
        }

        Attack(_room[6]);
        Fight(1);

        await Assert.That(_room[7].IsInBattle).IsTrue();
        await Assert.That(Fighting()).IsEqualTo(3);
    }

    private void Attack(Npc npc) => npc.OnDamageReceived(_attacker, 10);

    private void Fight(int passes, Npc only = null)
    {
        for (var i = 0; i < passes; i++)
            foreach (var npc in _room.Where(npc => npc.IsInBattle && (only == null || ReferenceEquals(npc, only))).ToList())
                npc.Ai.GetCurrentBehavior().UpdateAggroHelp(_attacker);
    }

    private int Fighting() => _room.Count(npc => npc.IsInBattle);

    private Npc Place(uint objId, float x, float y, bool monster = true)
    {
        var npc = new Npc
        {
            ObjId = objId, Hp = 100, ParentWorld = _world, IsVisible = true,
            Template = new NpcTemplate { Scale = 1f, AttackStartRangeScale = 1f, Aggression = monster, AcceptAggroLink = monster, AggroLinkHelpDist = 6f }
        };
        npc.Transform.Local.SetPosition(x, y, 100f);
        npc.Region = _world.GetRegionByPos(npc.Transform.World.Position);
        npc.Region.AddObject(npc);
        npc.Ai = new DefaultAiCharacter { Owner = npc };
        npc.Ai.Start();
        npc.Ai.GoToDefaultBehavior();
        return npc;
    }

    private void Install<T>(T instance) where T : Singleton<T>
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }

    private static void SetField<T>(T instance, string name, object value) =>
        typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);
}
