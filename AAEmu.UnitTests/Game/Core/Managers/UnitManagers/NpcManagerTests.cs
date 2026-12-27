using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;

using Microsoft.Data.Sqlite;

namespace AAEmu.UnitTests.Game.Core.Managers.UnitManagers;

public class NpcManagerTests
{
    [Test]
    public async Task Constructor_DoesNotCallDeps()
    {
        var mockObjId = Mock.Of<IObjectIdManager>();
        var mockModel = Mock.Of<IModelManager>();
        var mockFaction = Mock.Of<IFactionManager>();
        var mockItem = Mock.Of<IItemManager>();
        var mockAI = Mock.Of<IAIManager>();
        var manager = new NpcManager(mockObjId.Object, mockModel.Object, mockFaction.Object, mockItem.Object, mockAI.Object);

        await Assert.That(manager).IsNotNull();
        Mock.VerifyNoOtherCalls(mockObjId);
        Mock.VerifyNoOtherCalls(mockModel);
        Mock.VerifyNoOtherCalls(mockFaction);
        Mock.VerifyNoOtherCalls(mockItem);
        Mock.VerifyNoOtherCalls(mockAI);
    }

    [Test]
    [Arguments(15718u, "Ghost of a First Hero")]
    [Arguments(15766u, "Ghost of a First Hero")]
    [Arguments(15723u, "")]
    [Arguments(15767u, "")]
    public async Task GetSentName_OnlyHeroGhostsWithoutAName_GetOne(uint templateId, string expected)
    {
        await Assert.That(NpcManager.GetSentName(templateId)).IsEqualTo(expected);
    }

    [Test]
    public async Task LoadMerchants_GoodsOfANpc_AreInItsShop()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE merchants (id INTEGER PRIMARY KEY, npc_id INTEGER, item_id INTEGER, grade_id INTEGER, kind_id INTEGER);
                CREATE TABLE merchant_packs (id INTEGER PRIMARY KEY, pack_id INTEGER, item_id INTEGER, grade_id INTEGER, kind_id INTEGER);
                INSERT INTO merchants VALUES (1, 100, 5000, 0, 1), (2, 100, 5001, 2, 1), (3, 200, 5002, 0, 1);
                INSERT INTO merchant_packs VALUES (1, 7, 6000, 0, 1);
                """;
            command.ExecuteNonQuery();
        }

        var manager = new NpcManager(Mock.Of<IObjectIdManager>().Object, Mock.Of<IModelManager>().Object, Mock.Of<IFactionManager>().Object,
            Mock.Of<IItemManager>().Object, Mock.Of<IAIManager>().Object);
        manager.LoadMerchants(connection);

        await Assert.That(manager.GetGoods(100).Items.Select(item => (item.ItemId, item.Grade))).IsEquivalentTo([(5000u, (byte)0), (5001u, (byte)2)]);
        await Assert.That(manager.GetGoods(200).SellsItem(5002)).IsTrue();
        await Assert.That(manager.GetGoods(200).SellsItem(5000)).IsFalse();
        await Assert.That(manager.GetGoods(300)).IsNull();
        await Assert.That(manager.PackSells(7, 6000)).IsTrue();
        await Assert.That(manager.PackSells(7, 5000)).IsFalse();
        await Assert.That(manager.PackSells(8, 6000)).IsFalse();
    }
}