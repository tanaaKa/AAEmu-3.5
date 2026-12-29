using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Buffs;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.StaticValues;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

[NotInParallel]
public class PatronTests
{
    private const uint PatronId = (uint)BuffConstants.Patron;
    private const uint BlessingId = (uint)BuffConstants.DaruBlessing;
    private static readonly ulong s_botAccount = AppConfiguration.Instance.Bots.AccountIdBase;
    private readonly SingletonScope _scope = new();

    [Before(Test)]
    public void Setup()
    {
        var skills = new SkillManager(null, null);
        SingletonScope.SetField(skills, "_buffs", new Dictionary<uint, BuffTemplate>
        {
            [PatronId] = new() { Id = PatronId, Kind = BuffKind.Hidden, System = true },
            [BlessingId] = new() { Id = BlessingId, Kind = BuffKind.Hidden, System = true }
        });
        SingletonScope.SetField(skills, "_buffTags", new Dictionary<uint, List<uint>>());
        SingletonScope.SetField(skills, "_buffTriggers", new Dictionary<uint, List<BuffTriggerTemplate>>());
        SingletonScope.SetField(skills, "_skillModifiers", new Dictionary<uint, List<SkillModifier>>());
        SingletonScope.SetField(skills, "_combatBuffs", new Dictionary<uint, List<CombatBuffTemplate>>());
        _scope.Install(skills);
        var buffData = new BuffGameData();
        SingletonScope.SetField(buffData, "_buffModifiers", new Dictionary<uint, List<BuffModifier>>());
        _scope.Install(buffData);
        var tasks = _scope.Install(new TaskManager(null));
        _scope.Install(new EffectTaskManager(tasks));
    }

    [After(Test)]
    public void TearDown() => _scope.Dispose();

    [Test]
    public async Task GivePatronBuff_PlayerGetsItOnce_BotNever()
    {
        var player = MakeCharacter(7);
        var bot = MakeCharacter(s_botAccount);

        player.GivePatronBuff();
        player.GivePatronBuff();
        bot.GivePatronBuff();

        await Assert.That(player.IsPatron).IsTrue();
        var hidden = new List<Buff>();
        player.Buffs.GetAllBuffs([], [], hidden, true);
        await Assert.That(hidden.Count(buff => buff.Template.BuffId == PatronId)).IsEqualTo(1);
        await Assert.That(hidden.Count(buff => buff.Template.BuffId == BlessingId)).IsEqualTo(1);
        await Assert.That(bot.Buffs.CheckBuff(BlessingId)).IsFalse();
        await Assert.That(player.Connection.Payment.PremiumState).IsTrue();
        await Assert.That(bot.IsPatron).IsFalse();
        await Assert.That(bot.Connection.Payment.PremiumState).IsFalse();
    }

    [Test]
    public async Task GivePatronBuff_AfterAnArenaRemovedEveryBuff_ComesBack()
    {
        var player = MakeCharacter(7);
        player.GivePatronBuff();
        player.Buffs.RemoveAllEffects();
        await Assert.That(player.IsPatron).IsFalse();

        player.GivePatronBuff();

        await Assert.That(player.IsPatron).IsTrue();
        await Assert.That(player.Buffs.CheckBuff(BlessingId)).IsTrue();
    }

    [Test]
    [Arguments(100, 20f, 120)]
    [Arguments(100, 0f, 100)]
    [Arguments(100, -500f, 0)]
    [Arguments(-100, 20f, -100)]
    [Arguments(2_000_000_000, 0f, 2_000_000_000)]
    public async Task BoostExp_RaisesOnlyGains(int experience, float percent, int expected)
    {
        await Assert.That(Character.BoostExp(experience, percent)).IsEqualTo(expected);
    }

    [Test]
    public async Task ChangeGamePoints_BadgeBonus_CountsForEarningsAndNotForPrices()
    {
        var player = MakeCharacter(7);
        player.VocationPoint = 1000;
        player.AddBonus(1, new Bonus
        {
            Template = new BonusTemplate { Attribute = UnitAttribute.LivingPointGainMul, ModifierType = UnitModifierType.Value },
            Value = 10
        });

        player.ChangeGamePoints(GamePointKind.Vocation, -100);
        await Assert.That(player.VocationPoint).IsEqualTo(900);
        player.ChangeGamePoints(GamePointKind.Vocation, 100);
        await Assert.That(player.VocationPoint).IsEqualTo(1010);
    }

    [Test]
    public async Task GetMaxLabor_IsTenThousandForPatrons()
    {
        await Assert.That(TimedRewardsManager.GetMaxLabor(true)).IsEqualTo((short)10000);
        await Assert.That(TimedRewardsManager.GetMaxLabor(false)).IsEqualTo((short)2000);
    }

    [Test]
    [Arguments(20_000, true, 19_000)]
    [Arguments(20_000, false, 18_000)]
    [Arguments(15, false, 13)]
    [Arguments(2_000_000_000, true, 1_900_000_000)]
    public async Task CalculateSellerShare_HalvesTheTradeFeeForPatrons(int price, bool patron, int share)
    {
        await Assert.That(AuctionManager.CalculateSellerShare(price, patron)).IsEqualTo(share);
    }

    [Test]
    public async Task SaleSellerBody_NamesTheReductionOnlyForPatrons()
    {
        await Assert.That(MailForAuction.SaleSellerBody("Oak", 7, 380000, 400000, 20000, 4000, true, 3))
            .IsEqualTo("body('Oak', 7, 380000, 400000, 20000, 4000, 50, '5%', 11)");
        await Assert.That(MailForAuction.SaleSellerBody("Oak", 7, 360000, 400000, 40000, 4000, false, 3))
            .IsEqualTo("body('Oak', 7, 360000, 400000, 40000, 4000)");
    }

    [Test]
    [Arguments(true, (byte)100)]
    [Arguments(false, (byte)40)]
    public async Task DoRepair_AwayFromABlacksmith_OnlyWorksForPatrons(bool patron, byte durability)
    {
        var items = new ItemManager(null, null, null, null, null, null);
        SingletonScope.SetField(items, "_config", new ItemConfig { DurabilityRepairCostFactor = 0 });
        SingletonScope.SetField(items, "_grades", new Dictionary<int, GradeTemplate> { [0] = new() });
        _scope.Install(items);
        _scope.Install(new WorldManager(null, null, null, null, null));
        var player = MakeCharacter(patron ? 7 : s_botAccount);
        player.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        typeof(Inventory).GetProperty(nameof(Inventory.Bag))!.SetValue(player.Inventory, new ItemContainer(player.Id, SlotType.Inventory, false, player));
        player.GivePatronBuff();
        var sword = new WornSword(new EquipItemTemplate { Id = 42 }) { Id = 1, Durability = 40 };
        player.Equipment.Items.Add(sword);

        player.DoRepair([sword]);

        await Assert.That(sword.Durability).IsEqualTo(durability);
    }

    [Test]
    [Arguments(false, 1, (byte)2)]
    [Arguments(true, 0, (byte)1)]
    public async Task CharacterData_TellsTheClientThePatronPoints(bool bot, int points, byte grade)
    {
        var character = MakeCharacter(bot ? s_botAccount : 7);
        character.Name = "Tester";
        character.FactionName = string.Empty;
        character.Faction = new SystemFaction();
        character.ModelParams = new UnitCustomModelParams();
        character.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        typeof(Inventory).GetProperty(nameof(Inventory.Equipment))!.SetValue(character.Inventory, character.Equipment);
        character.Gift = 0x1234567;

        var stream = new PacketStream();
        character.Write(stream);

        // The two points stand right before the gift, which is followed by the date, the name change flag and the ability resource
        const int AfterThePoints = sizeof(int) + sizeof(long) + sizeof(byte) + sizeof(int);
        var tail = new PacketStream(stream.GetBytes()[^(AfterThePoints + 2 * sizeof(int))..]);
        await Assert.That(tail.ReadInt32()).IsEqualTo(points);
        await Assert.That(tail.ReadInt32()).IsEqualTo(points);
        await Assert.That(tail.ReadInt32()).IsEqualTo(character.Gift);
        await Assert.That(character.PremiumGrade).IsEqualTo(grade);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task AccountInfo_TellsTheClientThePaidTimeThatIsLeft(bool bot)
    {
        var payment = MakeCharacter(bot ? s_botAccount : 7).Connection.Payment;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var stream = new PacketStream(new SCAccountInfoPacket(payment).Write(new PacketStream()).GetBytes());

        await Assert.That(stream.ReadInt32()).IsEqualTo(1);
        await Assert.That(stream.ReadInt32()).IsEqualTo(1);
        await Assert.That(stream.ReadInt64()).IsBetween(1, now);
        var end = stream.ReadInt64();
        await Assert.That(end).IsGreaterThan(now);
        await Assert.That(stream.ReadInt64()).IsBetween(bot ? 0 : end - now - 5, bot ? 0 : end - now);
        await Assert.That(stream.ReadInt32()).IsEqualTo(0);
        await Assert.That(stream.LeftBytes).IsEqualTo(0);
    }

    private static CharacterMock MakeCharacter(ulong accountId)
    {
        var character = new CharacterMock { Id = 1, ObjId = 100, AccountId = accountId };
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true }) { AccountId = accountId, ActiveChar = character };
        return character;
    }

    private sealed class WornSword(ItemTemplate template) : EquipItem(1, template, 1)
    {
        public override byte MaxDurability => 100;
    }
}
