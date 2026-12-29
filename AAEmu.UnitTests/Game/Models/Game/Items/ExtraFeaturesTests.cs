using AAEmu.Commons.IO;
using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.UnitTests.Utils;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Models.Game.Items;

/// <summary>
/// Special storage chests, refining and crates with the shipped database
/// </summary>
[NotInParallel]
public sealed class ExtraFeaturesTests
{
    private readonly SingletonScope _scope = new();

    [After(Test)]
    public void TearDown() => _scope.Dispose();

    [Test]
    [Arguments(false, 5, false, true)]
    [Arguments(false, 5, true, false)]
    [Arguments(true, 5, true, true)]
    [Arguments(true, 6, false, false)]
    public async Task Chest_TakesBoundItemsAndOtherKindsOnlyAsItShould(bool special, int category, bool bound, bool expected)
    {
        var chest = NewChest(special, 5);
        var item = new Item(1, new ItemTemplate { Id = 7, MaxCount = 1, CategoryId = category }, 1);
        if (bound)
            item.SetFlag(ItemFlag.SoulBound);

        await Assert.That(chest.ItemContainer.CanAccept(item, 0)).IsEqualTo(expected);
    }

    [Test]
    public async Task SpecialChest_OpensOnlyForItsOwner_WhateverItsSetting()
    {
        var chest = NewChest(true);
        chest.Data = (int)AAEmu.Game.Models.Game.Housing.HousingPermission.Public;

        await Assert.That(chest.CanOpen(new Character(new UnitCustomModelParams()) { Id = 1 })).IsTrue();
        await Assert.That(chest.CanOpen(new Character(new UnitCustomModelParams()) { Id = 2 })).IsFalse();
    }

    [Test]
    public async Task ChestContents_AreOnlyReachableWhileTheChestIsOpen()
    {
        var chest = NewChest(true);
        var owner = new Character(new UnitCustomModelParams()) { Id = 1 };
        SingletonScope.SetField(owner, "_isOnline", true);

        await Assert.That(chest.ItemContainer.IsOpenedBy(owner)).IsFalse();
        chest.OpenedBy = owner;
        await Assert.That(chest.ItemContainer.IsOpenedBy(owner)).IsTrue();
        await Assert.That(chest.ItemContainer.IsOpenedBy(new Character(new UnitCustomModelParams()) { Id = 2 })).IsFalse();
    }

    [Test]
    [Arguments(26855u, 35525u, 0, 1, 10000)]
    [Arguments(40424u, 35525u, 9999, 0, 0)]
    [Arguments(40424u, 35564u, 10000, 2, 10000)]
    [Arguments(40424u, 35564u, 25000, 3, 10000)]
    [Arguments(26855u, 35564u, 25000, 0, 0)]
    public async Task Refining_RecipeDependsOnItemToolAndProficiency(uint itemId, uint skillId, int proficiency, int amount, int money)
    {
        var data = new ItemSmeltingGameData();
        LoadCompact(data.Load);

        var recipe = data.Find(itemId, skillId, proficiency);

        await Assert.That(recipe?.Amount ?? 0).IsEqualTo(amount);
        await Assert.That(recipe?.Money ?? 0).IsEqualTo(money);
        if (recipe != null)
            await Assert.That(recipe.Costs.Single()).IsEqualTo(new SmeltingCost(40491, 10));
    }

    [Test]
    public async Task Refining_ResultsFollowTheirWeights()
    {
        var data = new ItemSmeltingGameData();
        LoadCompact(data.Load);
        var recipe = data.Find(26855, 35525, 0);
        var random = new Random(3);

        var counts = Enumerable.Range(0, 10000).Select(_ => recipe.Roll(random)).CountBy(rolled => rolled).ToDictionary();

        await Assert.That(string.Join(",", recipe.Results.Select(result => result.ItemId))).IsEqualTo("40424,40434,40444");
        await Assert.That(counts[0]).IsBetween(4700, 5300);
        await Assert.That(counts[1]).IsBetween(3700, 4300);
        await Assert.That(counts[2]).IsBetween(850, 1150);
    }

    [Test]
    public async Task Crates_HaveTheirKeysAndOnlyContentsThatExist()
    {
        var templates = new Dictionary<uint, ItemTemplate>();
        var crates = _scope.Install(new KeyCrateGameData());
        var loot = _scope.Install(new LootGameData());
        LoadCompact((compact, server) =>
        {
            crates.Load(compact, server);
            loot.Load(compact, server);
            using var command = compact.CreateCommand();
            command.CommandText = "SELECT id, max_stack_size FROM items";
            using var reader = command.ExecuteReader();
            while (reader.Read())
                templates[(uint)reader.GetInt32(0)] = new ItemTemplate { Id = (uint)reader.GetInt32(0), MaxCount = reader.GetInt32(1) };
        });
        var items = new ItemManager(null, null, null, null, null, null);
        SingletonScope.SetField(items, "_templates", templates);
        _scope.Install(items);

        foreach (var (crate, key) in new[] { (42333u, 42335u), (42078u, 42336u) })
        {
            await Assert.That(crates.GetKeys(crate).Single()).IsEqualTo(key);
            var contents = crates.GetContents(crate);
            await Assert.That(contents.Loots.All(entry => templates.ContainsKey(entry.ItemId))).IsTrue();

            var rolls = Enumerable.Range(0, 300).Select(_ => contents.GeneratePackNewV2(1f, 1f, null, ActabilityType.None)).ToList();
            await Assert.That(rolls.All(roll => roll.Count == 2 && roll.Exists(entry => entry.itemId == 500))).IsTrue();
            await Assert.That(rolls.SelectMany(roll => roll).Select(entry => entry.itemId).Distinct().Count()).IsEqualTo(3);
        }

        await Assert.That(crates.IsCrate(42335)).IsFalse();
    }

    [Test]
    public async Task CratePacket_WithAnError_StopsAfterIt()
    {
        var bytes = new SCGachaLootPackItemResultPacket(ErrorMessageType.BagFull, [], true).Write(new PacketStream()).GetBytes();

        await Assert.That(bytes.Length).IsEqualTo(2);
    }

    private static DoodadCoffer NewChest(bool special, params int[] categories)
    {
        var func = special ? new DoodadFuncPrivateCoffer { Capacity = 10 } : null;
        foreach (var category in categories)
            func?.AllowedItemCategoryIds.Add(category);
        return new DoodadCoffer
        {
            OwnerId = 1,
            OwnerType = DoodadOwnerType.Housing,
            PrivateCoffer = func,
            ItemContainer = new CofferContainer(1, false) { ContainerSize = 10 }
        };
    }

    private static void LoadCompact(Action<SqliteConnection, SqliteConnection> load)
    {
        using var compact = Open("compact.sqlite3");
        using var server = Open("compact.server.table.sqlite3");
        load(compact, server);
    }

    private static SqliteConnection Open(string file)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(FileManager.AppPath, "Data", file),
            Mode = SqliteOpenMode.ReadOnly
        }.ConnectionString);
        connection.Open();
        return connection;
    }
}
