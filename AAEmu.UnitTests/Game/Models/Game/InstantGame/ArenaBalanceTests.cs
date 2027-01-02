using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.InstantGame;
using AAEmu.Game.Models.Game.InstantGame.Static;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;
using AAEmu.UnitTests.Game.Core.Managers;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

using RuntimeInstantGame = AAEmu.Game.Models.Game.InstantGame.InstantGame;

namespace AAEmu.UnitTests.Game.Models.Game.InstantGame;

[NotInParallel]
public class ArenaBalanceTests
{
    private const uint PassiveId = 910001;
    private const uint FoodId = 910002;
    private const uint GearId = 42;
    private static readonly uint[] s_roles =
    [
        ArenaRoles.DefensiveFighter, ArenaRoles.OffensiveFighter, ArenaRoles.RangedRogue, ArenaRoles.WarMage,
        ArenaRoles.MeleeRogue, ArenaRoles.WarPriest, ArenaRoles.ShieldMage, ArenaRoles.ShieldPriest
    ];

    private readonly SingletonScope _scope = new();
    private FieldInfo _formulasLoaded;
    private object _previousLoaded;

    [Before(Test)]
    public void SetUp()
    {
        _scope.Install(SkillManagerLoadTests.GetLoadedManager());
        var buffs = new BuffGameData();
        using (var compact = SkillManagerLoadTests.OpenSourceConnection("compact.sqlite3"))
        using (var server = SkillManagerLoadTests.OpenSourceConnection("compact.server.table.sqlite3"))
            buffs.Load(compact, server);
        _scope.Install(buffs);
        var tasks = _scope.Install(new TaskManager(new TickManager()));
        _scope.Install(new EffectTaskManager(tasks));

        var items = new ItemManager(null, null, null, null, null, null);
        SingletonScope.SetField(items, "_itemUnitModifiers", new Dictionary<uint, List<BonusTemplate>>
        {
            [GearId] =
            [
                new BonusTemplate { Attribute = UnitAttribute.MeleeDpsInc, ModifierType = UnitModifierType.Value, Value = 900_000 },
                new BonusTemplate { Attribute = UnitAttribute.Armor, ModifierType = UnitModifierType.Value, Value = 9_000 }
            ]
        });
        _scope.Install(items);

        _formulasLoaded = typeof(FormulaManager).GetField("_loaded", BindingFlags.Static | BindingFlags.NonPublic)!;
        _previousLoaded = _formulasLoaded.GetValue(null);
        _formulasLoaded.SetValue(null, false);
        _scope.Install(new FormulaManager()).Load();
    }

    [After(Test)]
    public void TearDown()
    {
        _formulasLoaded?.SetValue(null, _previousLoaded);
        _scope.Dispose();
    }

    [Test]
    [Arguments(1u)]
    [Arguments(3u)]
    public async Task Match_WithTheSameRole_MakesAStrongAndAWeakPlayerEqual(uint corpsSize)
    {
        var strong = Player(1, 55, geared: true);
        var weak = Player(2, 30, geared: false);
        var before = Stats(strong);
        await Assert.That(before).IsNotEqualTo(Stats(weak));
        var game = Match(corpsSize, 55, strong, weak);

        Call(game, "ResetPlayersForStart");
        foreach (var player in new[] { strong, weak })
            game.PickBuff(player, ArenaRoles.OffensiveFighter, 1);

        await Assert.That(strong.Buffs.CheckBuff(ArenaRoles.OffensiveFighter)).IsTrue();
        await Assert.That(Stats(strong)).IsEqualTo(Stats(weak));
        await Assert.That(strong.DpsInc).IsGreaterThan(600_000);
        await Assert.That(weak.GetAbLevel(AbilityType.General)).IsEqualTo(55);
        await Assert.That(weak.GetTrainedAbLevel(AbilityType.General)).IsEqualTo(30);

        game.RemovePlayer(strong);

        await Assert.That(strong.Buffs.CheckBuff(ArenaRoles.OffensiveFighter)).IsFalse();
        await Assert.That(Stats(strong)).IsEqualTo(before);
        await Assert.That(strong.Hp).IsLessThanOrEqualTo(strong.MaxHp);
    }

    [Test]
    public async Task NextRound_KeepsTheRoleWithEverythingItBrings()
    {
        var player = Player(1, 40, geared: true);
        var game = Match(1, 55, player);
        Call(game, "ResetPlayersForStart");
        game.PickBuff(player, ArenaRoles.DefensiveFighter, 1);
        var before = Stats(player);
        var members = (Dictionary<Character, InstantGameTeamMember>)typeof(RuntimeInstantGame)
            .GetField("_members", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(game)!;
        player.Hp = 1;

        typeof(RuntimeInstantGame).GetMethod("ResetCharacter", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [player, members[player], false]);

        await Assert.That(Stats(player)).IsEqualTo(before);
        await Assert.That(player.Hp).IsEqualTo(player.MaxHp);
    }

    [Test]
    public async Task Match_RemovesFoodAndKeepsLearnedPassives()
    {
        var player = Player(1, 55, geared: true);
        player.Buffs.AddBuff(Buff(player, PassiveId, passive: true));
        player.Buffs.AddBuff(Buff(player, FoodId, passive: false));
        var game = Match(1, 0, player);

        Call(game, "ResetPlayersForStart");

        await Assert.That(player.Buffs.CheckBuff(PassiveId)).IsTrue();
        await Assert.That(player.Buffs.CheckBuff(FoodId)).IsFalse();
        // The Gladiator Arena has no lent level, the own gear counts there
        await Assert.That(player.IgnoresGear).IsFalse();
        await Assert.That(player.DpsInc).IsGreaterThan(900_000);
    }

    [Test]
    public async Task Opening_GivesARoleOnlyToThoseWithoutOne()
    {
        var chooser = Player(1, 55, geared: false);
        var late = Player(2, 55, geared: false);
        late.Ability1 = AbilityType.Magic;
        var game = Match(1, 55, chooser, late);
        game.PickBuff(chooser, ArenaRoles.ShieldPriest, 1);

        Call(game, "OpenFirstRound");

        var given = s_roles.Where(late.Buffs.CheckBuff).ToArray();
        await Assert.That(s_roles.Where(chooser.Buffs.CheckBuff)).IsEquivalentTo([ArenaRoles.ShieldPriest]);
        await Assert.That(given).IsEquivalentTo([ArenaRoles.WarMage]);
    }

    [Test]
    [Arguments(BotStyle.Healer, WeaponWieldKind.OneHanded, true, ArenaRoles.ShieldPriest)]
    [Arguments(BotStyle.Healer, WeaponWieldKind.TwoHanded, false, ArenaRoles.WarPriest)]
    [Arguments(BotStyle.Mage, WeaponWieldKind.OneHanded, true, ArenaRoles.ShieldMage)]
    [Arguments(BotStyle.Mage, WeaponWieldKind.TwoHanded, false, ArenaRoles.WarMage)]
    [Arguments(BotStyle.Archer, WeaponWieldKind.TwoHanded, false, ArenaRoles.RangedRogue)]
    [Arguments(BotStyle.Tank, WeaponWieldKind.OneHanded, true, ArenaRoles.DefensiveFighter)]
    [Arguments(BotStyle.Melee, WeaponWieldKind.TwoHanded, false, ArenaRoles.OffensiveFighter)]
    [Arguments(BotStyle.Melee, WeaponWieldKind.DuelWielded, false, ArenaRoles.MeleeRogue)]
    [Arguments(BotStyle.None, WeaponWieldKind.None, false, ArenaRoles.MeleeRogue)]
    public async Task Choose_WithTreesAndWeapons_FitsBoth(BotStyle style, WeaponWieldKind wield, bool shield, uint expected)
    {
        await Assert.That(ArenaRoles.Choose(s_roles, style, wield, shield)).IsEqualTo(expected);
        await Assert.That(ArenaRoles.Choose([9000322u, 9000323u], style, wield, shield)).IsEqualTo(9000322u);
    }

    [Test]
    public async Task BalanceLevelChanged_WritesTheUnitAndOneByte()
    {
        var packet = new SCBalanceLevelChangedPacket(0x010203, 55);

        await Assert.That(packet.TypeId).IsEqualTo((ushort)0x25B);
        await Assert.That(Convert.ToHexString(packet.Write(new PacketStream()).GetBytes())).IsEqualTo("03020137");
    }

    private static (int, int, int, int, int, int, int, int, int, int, int, float) Stats(Character player) =>
        (player.Str, player.Dex, player.Sta, player.Int, player.MaxHp, player.MaxMp, player.Armor, player.MagicResistance,
            player.DpsInc, player.Dps, player.MDps, player.LevelDps);

    private static CharacterMock Player(uint id, byte level, bool geared)
    {
        var player = new CharacterMock { Id = id, ObjId = 100 + id, Name = $"Player{id}", Level = level, Hp = 1 };
        typeof(Character).GetField("_isOnline", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(player, true);
        if (geared)
            player.Equipment.Items.Add(new StrongGear());
        player.UpdateGearBonuses(null, null);
        return player;
    }

    private static Buff Buff(Character owner, uint id, bool passive) =>
        new(owner, owner, new SkillCasterUnit(owner.ObjId), new BuffTemplate { Id = id }, null, DateTime.UtcNow) { Passive = passive };

    private static RuntimeInstantGame Match(uint corpsSize, byte balanceLevel, params Character[] players)
    {
        var game = (RuntimeInstantGame)RuntimeHelpers.GetUninitializedObject(typeof(RuntimeInstantGame));
        var battlefield = new Battlefield
        {
            Id = 7, ZoneKey = 302, BalanceLevel = balanceLevel,
            RuleSet = new GameRuleSet { Mode = 1, CorpsSize = corpsSize, RoundWinAllKillCorps = true, PlayRoundCount = 3, VictoryRoundWinCount = 2 }
        };
        if (balanceLevel > 0)
            battlefield.PickBuffIds.UnionWith(s_roles);
        var team = new InstantGameTeamResult(VictoryState.Lose, 1);
        Set(game, "_battlefield", battlefield);
        Set(game, "_zoneInstanceId", new ZoneInstanceId(302, 100));
        Set(game, "_players", players.ToList());
        Set(game, "_characterCorps", players.ToDictionary(player => player, _ => InstantCorps.Corps1));
        Set(game, "_members", players.ToDictionary(player => player, player => new InstantGameTeamMember { Character = player, Corps = team }));
        Set(game, "_round", 1);
        Set(game, "_roundOpensAt", long.MaxValue);
        Set(game, "_qualifiedId", 1UL);
        return game;
    }

    private static void Set(RuntimeInstantGame game, string name, object value) =>
        typeof(RuntimeInstantGame).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);

    private static void Call(RuntimeInstantGame game, string name) =>
        typeof(RuntimeInstantGame).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(game, null);

    private sealed class StrongGear() : EquipItem(1, new EquipItemTemplate { Id = GearId }, 1)
    {
        public override int Str => 500;
        public override int Dex => 500;
        public override int Sta => 500;
        public override int Int => 500;
    }
}
