using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Models.Game.Items.Loots;

[NotInParallel]
public class LootBoxTests
{
    private const uint Pack = 9000027;
    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];
    private readonly Dictionary<uint, ItemTemplate> _templates = [];
    private readonly Dictionary<uint, LootPack> _packs = [];
    private readonly Character _character = new(new UnitCustomModelParams()) { Id = 29, ObjId = 44 };
    private ItemContainer _bag;

    [Before(Test)]
    public void SetUp()
    {
        var items = new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null);
        SetField(items, "_allItems", new Dictionary<ulong, Item>());
        SetField(items, "_templates", _templates);
        Install(items);

        var loot = new LootGameData();
        SetField(loot, "_lootPacks", _packs);
        Install(loot);

        _bag = new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 5 };
        _character.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SetField(_character.Inventory, "<Bag>k__BackingField", _bag);
    }

    [After(Test)]
    public void RestoreManagers()
    {
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
    }

    [Test]
    public async Task CheckUse_BoxWithoutContents_IsRefused()
    {
        await Assert.That(CheckUse(new GainLootPackItemEffect { LootPackId = Pack })).IsEqualTo(SkillResult.Failure);
    }

    [Test]
    public async Task CheckUse_ItemWithAnotherEffect_StillWorksWithoutContents()
    {
        await Assert.That(CheckUse(new GainLootPackItemEffect { LootPackId = Pack }, new BuffEffect())).IsEqualTo(SkillResult.Success);
    }

    [Test]
    public async Task CheckUse_ItemThatIsNoBox_IsNotTouched()
    {
        await Assert.That(CheckUse(new BuffEffect())).IsEqualTo(SkillResult.Success);
    }

    [Test]
    [Arguments(5, SkillResult.Success)]
    [Arguments(6, SkillResult.BagFull)]
    public async Task CheckUse_ContentsMustFitTogether(int kinds, SkillResult expected)
    {
        FillPack(Enumerable.Range(1, kinds).Select(id => ((uint)id, 1, 1)).ToArray());

        await Assert.That(CheckUse(new GainLootPackItemEffect { LootPackId = Pack })).IsEqualTo(expected);
    }

    [Test]
    [Arguments(100, 0, 1)]
    [Arguments(101, 0, 2)]
    [Arguments(100, 40, 1)]
    [Arguments(60, 40, 0)]
    public async Task CountSlotsNeeded_UsesStacksThatAreAlreadyThere(int amount, int owned, int slots)
    {
        FillPack((7, amount, 100));
        if (owned > 0)
            _bag.Items.Add(new Item(1, 7, _templates[7], owned) { SlotType = SlotType.Inventory, HoldingContainer = _bag });

        await Assert.That(_packs[Pack].CountSlotsNeeded(_character)).IsEqualTo(slots);
    }

    [Test]
    public async Task KitPatch_FillsTheKitAndKeepsContentsThatExist()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Run(connection, """
            CREATE TABLE loots (id INTEGER PRIMARY KEY, "group" INTEGER, item_id INTEGER, drop_rate INTEGER,
                min_amount INTEGER, max_amount INTEGER, loot_pack_id INTEGER, grade_id INTEGER,
                always_drop BOOLEAN DEFAULT 'f', msg_to_world BOOLEAN DEFAULT 'f');
            INSERT INTO loots VALUES (1, 0, 5, 1, 1, 1, 9000024, 0, 't', 'f');
            """);

        Run(connection, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SQL", "patches", "server", "startup", "2026-12-28-catch-up-kit-contents.sql")));

        await Assert.That(Run(connection, "SELECT count(*) FROM loots WHERE loot_pack_id = 9000027 AND always_drop = 't'")).IsEqualTo(16L);
        await Assert.That(Run(connection, "SELECT max_amount FROM loots WHERE loot_pack_id = 9000027 AND item_id = 29730")).IsEqualTo(100L);
        await Assert.That(Run(connection, "SELECT count(*) FROM loots WHERE loot_pack_id = 9000024")).IsEqualTo(1L);
        await Assert.That(Run(connection, "SELECT count(*) FROM loots WHERE loot_pack_id IN (9000025, 9000026)")).IsEqualTo(10L);
    }

    [Test]
    [Arguments(9000845, 5L, 5L + 50 + 1 + 4 + 50)]
    [Arguments(9000846, 5L, 5L + 25 + 1 + 50 + 1)]
    [Arguments(9000847, 4L, 1L + 50 + 50 + 10)]
    [Arguments(9000848, 4L, 16L + 100 + 100 + 1)]
    public async Task AdventurerKitPatch_FillsAllFourKits(int pack, long items, long pieces)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Run(connection, """
            CREATE TABLE loots (id INTEGER PRIMARY KEY, "group" INTEGER, item_id INTEGER, drop_rate INTEGER,
                min_amount INTEGER, max_amount INTEGER, loot_pack_id INTEGER, grade_id INTEGER,
                always_drop BOOLEAN DEFAULT 'f', msg_to_world BOOLEAN DEFAULT 'f');
            """);

        var patch = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SQL", "patches", "server", "startup", "2026-12-28-adventurer-kits-contents.sql"));
        Run(connection, patch);
        Run(connection, patch);

        await Assert.That(Run(connection, $"SELECT count(*) FROM loots WHERE loot_pack_id = {pack} AND always_drop = 't'")).IsEqualTo(items);
        await Assert.That(Run(connection, $"SELECT sum(max_amount) FROM loots WHERE loot_pack_id = {pack}")).IsEqualTo(pieces);
        await Assert.That(Run(connection, "SELECT grade_id FROM loots WHERE item_id = 39079")).IsEqualTo(6L);
    }

    [Test]
    [Arguments(4, 0, true)]
    [Arguments(5, 0, false)]
    [Arguments(5, 1, true)]
    public async Task CanGive_ItemsMustFitTogether(int kinds, int slotsFreed, bool expected)
    {
        FillPack(Enumerable.Range(1, kinds).Select(id => ((uint)id, 1, 1)).ToArray());
        _templates[99] = new ItemTemplate { Id = 99, MaxCount = 1 };
        _bag.Items.Add(new Item(1, 99, _templates[99], 1) { SlotType = SlotType.Inventory, HoldingContainer = _bag });
        _bag.UpdateFreeSlotCount();

        var contents = Enumerable.Range(1, kinds).Select(id => ((uint)id, 1, (byte)0, 0u)).ToList();

        await Assert.That(LootPack.CanGive(_character, contents, slotsFreed)).IsEqualTo(expected);
    }

    [Test]
    public async Task ArenaRewardBoxPatch_GivesTwoToFourMedals()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Run(connection, """
            CREATE TABLE loots (id INTEGER PRIMARY KEY, "group" INTEGER, item_id INTEGER, drop_rate INTEGER,
                min_amount INTEGER, max_amount INTEGER, loot_pack_id INTEGER, grade_id INTEGER,
                always_drop BOOLEAN DEFAULT 'f', msg_to_world BOOLEAN DEFAULT 'f');
            """);

        var patch = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SQL", "patches", "server", "startup", "2026-12-29-arena-reward-box-contents.sql"));
        Run(connection, patch);
        Run(connection, patch);

        await Assert.That(Run(connection, "SELECT count(*) FROM loots")).IsEqualTo(1L);
        await Assert.That(Run(connection, "SELECT count(*) FROM loots WHERE loot_pack_id = 9000833 AND item_id = 29730 AND min_amount = 2 AND max_amount = 4 AND always_drop = 't'")).IsEqualTo(1L);
    }

    [Test]
    [Arguments(8000419, 3L, 7L)]
    [Arguments(8000421, 4L, 14L)]
    [Arguments(8000607, 4L, 10L)]
    [Arguments(8000608, 2L, 2L)]
    public async Task AchievementBoxPatch_FillsTheBoxesOnce(int pack, long items, long pieces)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        Run(connection, """
            CREATE TABLE loots (id INTEGER PRIMARY KEY, "group" INTEGER, item_id INTEGER, drop_rate INTEGER,
                min_amount INTEGER, max_amount INTEGER, loot_pack_id INTEGER, grade_id INTEGER,
                always_drop BOOLEAN DEFAULT 'f', msg_to_world BOOLEAN DEFAULT 'f');
            """);

        var patch = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SQL", "patches", "server", "startup", "2026-12-29-achievement-box-contents.sql"));
        Run(connection, patch);
        Run(connection, patch);

        await Assert.That(Run(connection, "SELECT count(DISTINCT loot_pack_id) FROM loots")).IsEqualTo(11L);
        await Assert.That(Run(connection, $"SELECT count(*) FROM loots WHERE loot_pack_id = {pack} AND always_drop = 't'")).IsEqualTo(items);
        await Assert.That(Run(connection, $"SELECT sum(max_amount) FROM loots WHERE loot_pack_id = {pack}")).IsEqualTo(pieces);
    }

    private SkillResult CheckUse(params EffectTemplate[] effects)
    {
        var skill = new SkillTemplate { Effects = effects.Select(effect => new SkillEffect { Template = effect }).ToList() };
        return GainLootPackItemEffect.CheckUse(_character, skill, new SkillItem { ItemTemplateId = 9000066 });
    }

    private void FillPack(params (uint Item, int Amount, int StackSize)[] contents)
    {
        foreach (var (item, _, stackSize) in contents)
            _templates.Add(item, new ItemTemplate { Id = item, MaxCount = stackSize });
        _packs.Add(Pack, new LootPack
        {
            Id = Pack,
            Loots = contents.Select(entry => new Loot { ItemId = entry.Item, MinAmount = entry.Amount, MaxAmount = entry.Amount, AlwaysDrop = true }).ToList()
        });
    }

    private static object Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void SetField<T>(T instance, string name, object value) =>
        typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

    private void Install<T>(T singleton) where T : Singleton<T>
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, singleton);
    }
}
