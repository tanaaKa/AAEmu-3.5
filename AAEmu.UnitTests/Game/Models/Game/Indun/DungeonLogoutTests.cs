using System.Collections;
using System.Reflection;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Indun;
using AAEmu.Game.Models.Game.Team;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.Game.World.Zones;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Indun;

[NotInParallel]
public class DungeonLogoutTests
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly Character _player = Create(5);
    private readonly Character _friend = Create(6);
    private readonly Mock<IWorldManager> _worlds = Mock.Of<IWorldManager>();
    private readonly Mock<ITeamManager> _teams = Mock.Of<ITeamManager>();
    private IndunManager _manager;
    private WorldInstance _world;
    private Dungeon _dungeon;

    private readonly FieldInfo _zoneManager = typeof(Singleton<ZoneManager>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
    private object _zoneManagerBefore;

    [After(Test)]
    public void Teardown() => _zoneManager.SetValue(null, _zoneManagerBefore);

    [Before(Test)]
    public void Setup()
    {
        var zoneManager = new ZoneManager(_worlds.Object);
        var zones = typeof(ZoneManager).GetField("_zones", Hidden)!;
        zones.SetValue(zoneManager, Activator.CreateInstance(zones.FieldType));
        _zoneManagerBefore = _zoneManager.GetValue(null);
        _zoneManager.SetValue(null, zoneManager);
        _manager = new IndunManager(Mock.Of<ITickManager>().Object, _worlds.Object, Mock.Of<IZoneManager>().Object, _teams.Object);
        _world = new WorldInstance(new WorldTemplate(), 0, true, 100);
        _dungeon = new Dungeon(new IndunZone { ZoneGroupId = 50 }, null, 0, null) { World = _world, FinishedLoading = true };
        typeof(Dungeon).GetField("_zoneInstanceId", Hidden)!.SetValue(_dungeon, new ZoneInstanceId(1, _world.Id));
        _world.DungeonInstance = _dungeon;
        _worlds.GetWorlds().Returns([_world]);
        _worlds.GetCharacterById(_player.Id).Returns(_player);
        _worlds.GetCharacterById(_friend.Id).Returns(_friend);
        _dungeon.PlayersWithAccess.Add(_player.Id);
    }

    [Test]
    public async Task OnLogout_Alone_RemovesTheDungeon()
    {
        await Assert.That(IsRemovedBy(() => _manager.OnLogout(_player))).IsTrue();
    }

    [Test]
    public async Task OnLogout_PartyMemberOnline_KeepsTheDungeonAndTheAccess()
    {
        SetField(_player, "_inParty", true);
        _dungeon.PlayersWithAccess.Add(_friend.Id);

        await Assert.That(IsRemovedBy(() => _manager.OnLogout(_player))).IsFalse();
        await Assert.That(_dungeon.PlayersWithAccess.Contains(_player.Id)).IsTrue();
    }

    [Test]
    public async Task OnLogout_PartyMemberOffline_RemovesTheDungeon()
    {
        SetField(_player, "_inParty", true);
        SetField(_friend, "_isOnline", false);
        _dungeon.PlayersWithAccess.Add(_friend.Id);

        await Assert.That(IsRemovedBy(() => _manager.OnLogout(_player))).IsTrue();
    }

    [Test]
    public async Task OnLogout_OnlyBotsLeft_RemovesTheDungeon()
    {
        SetField(_player, "_inParty", true);
        _friend.AccountId = AppConfiguration.Instance.Bots.AccountIdBase + 1;
        _dungeon.PlayersWithAccess.Add(_friend.Id);

        await Assert.That(IsRemovedBy(() => _manager.OnLogout(_player))).IsTrue();
    }

    [Test]
    public async Task OnLogout_PlayerIsAlreadyBack_LeavesTheNewVisitAlone()
    {
        await Assert.That(IsRemovedBy(() => _manager.OnLogout(Create(_player.Id)))).IsFalse();
        await Assert.That(_dungeon.PlayersWithAccess.Contains(_player.Id)).IsTrue();
    }

    [Test]
    public async Task OnLogout_SharedWorld_Stays()
    {
        typeof(Dungeon).GetProperty(nameof(Dungeon.IsSystem))!.SetValue(_dungeon, true);

        await Assert.That(IsRemovedBy(() => _manager.OnLogout(_player))).IsFalse();
    }

    [Test]
    public async Task RequestDeletion_Leader_RemovesTheDungeonOfTheParty()
    {
        FormParty(_player.Id);

        await Assert.That(IsRemovedBy(() => _manager.RequestDeletion(_player, new Zone { ZoneKey = 184 }))).IsTrue();
    }

    [Test]
    public async Task RequestDeletion_LeaderWhileMemberIsInside_KeepsTheDungeon()
    {
        FormParty(_player.Id);
        PutInside(_friend);

        await Assert.That(IsRemovedBy(() => _manager.RequestDeletion(_player, new Zone { ZoneKey = 184 }))).IsFalse();
    }

    [Test]
    public async Task RequestDeletion_Member_KeepsTheDungeon()
    {
        FormParty(_friend.Id);

        await Assert.That(IsRemovedBy(() => _manager.RequestDeletion(_player, new Zone { ZoneKey = 184 }))).IsFalse();
    }

    [Test]
    public async Task HasOtherPlayersInside_OwnerAndBot_CountNot()
    {
        PutInside(_player);
        _friend.AccountId = AppConfiguration.Instance.Bots.AccountIdBase + 1;
        PutInside(_friend);
        await Assert.That(_dungeon.HasOtherPlayersInside(_player)).IsFalse();

        _friend.AccountId = 1;
        await Assert.That(_dungeon.HasOtherPlayersInside(_player)).IsTrue();
    }

    private void FormParty(uint leader)
    {
        _dungeon.PlayersWithAccess.Add(_friend.Id);
        _world.Template.ZoneKeys.Add(184);
        _teams.GetTeamByObjId(_player.ObjId).Returns(new Team { OwnerId = leader });
    }

    private void PutInside(Character character) =>
        ((IDictionary)typeof(WorldInstance).GetField("_characters", Hidden)!.GetValue(_world)!)[character.ObjId] = character;

    /// <summary>
    /// Taking the world itself down needs the whole server, so only the decision is looked at
    /// </summary>
    private bool IsRemovedBy(Action action)
    {
        var isDestroyed = typeof(Dungeon).GetField("_isDestroyed", Hidden)!;
        try
        {
            action();
        }
        catch (Exception) when ((int)isDestroyed.GetValue(_dungeon)! != 0)
        {
            return true;
        }

        return (int)isDestroyed.GetValue(_dungeon)! != 0;
    }

    private static Character Create(uint id)
    {
        var character = new CharacterMock { Id = id, ObjId = 100 + id, Name = "Tester" + id };
        SetField(character, "_isOnline", true);
        return character;
    }

    private static void SetField(Character character, string name, object value) =>
        typeof(Character).GetField(name, Hidden)!.SetValue(character, value);
}
