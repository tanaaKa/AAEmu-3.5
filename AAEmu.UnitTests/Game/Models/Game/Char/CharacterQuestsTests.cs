using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

[NotInParallel]
public class CharacterQuestsTests
{
    private const uint TradePack = 1;
    private const uint Letter = 2;

    [Test]
    [Arguments(TradePack, false, true)]
    [Arguments(TradePack, true, false)]
    [Arguments(Letter, true, true)]
    public async Task CanAcceptSupplyItems_QuestHandsOutATradePack_NeedsAFreeBack(uint suppliedItem, bool carriesAPack, bool expected)
    {
        using var managers = new SingletonScope();
        var pack = new BackpackTemplate { Id = TradePack, BindType = ItemBindType.BindOnPickup, BackpackType = BackpackType.TradePack };
        var items = managers.Install(new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null));
        SingletonScope.SetField(items, "_templates", new Dictionary<uint, ItemTemplate> { [TradePack] = pack, [Letter] = new() { Id = Letter } });

        var owner = new CharacterMock { Id = 1, Name = "Ash" };
        owner.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SingletonScope.SetField(owner.Inventory, "<Bag>k__BackingField", new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 20 });
        SingletonScope.SetField(owner.Inventory, "<Equipment>k__BackingField", owner.Equipment);
        if (carriesAPack)
            owner.Equipment.Items.Add(new Backpack(5, pack, 1) { SlotType = SlotType.Equipment, Slot = (int)EquipmentItemSlot.Backpack });

        var quest = new QuestTemplate { Id = 10 };
        var supply = new QuestComponentTemplate(quest) { Id = 20, KindId = QuestComponentKind.Supply };
        supply.ActTemplates.Add(new QuestActSupplyItem(supply) { ItemId = suppliedItem });
        quest.Components[supply.Id] = supply;

        var accepts = (bool)typeof(CharacterQuests).GetMethod("CanAcceptSupplyItems", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(new CharacterQuests(owner), [quest])!;

        await Assert.That(accepts).IsEqualTo(expected);
    }

    [Test]
    [Arguments(10u, "0A0000001B")] // Already completed
    [Arguments(11u, "0B00000002")] // The server does not know this quest
    public async Task AcceptRequestedQuest_Refused_TellsTheClient(uint questId, string expected)
    {
        using var managers = new SingletonScope();
        var quests = managers.Install(new QuestManager(null, null));
        SingletonScope.SetField(quests, "_questTemplates", new Dictionary<uint, QuestTemplate> { [10] = new() { Id = 10 } });
        var received = new List<GamePacket>();
        var owner = new CharacterMock { Id = 1, Name = "Ash" };
        owner.Quests = new CharacterQuests(owner);
        owner.Quests.SetCompletedQuestFlag(10, true);
        owner.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = received.Add });

        var accepted = owner.Quests.AcceptRequestedQuest(questId, 0, 0, 0);

        await Assert.That(accepted).IsFalse();
        await Assert.That(received.Count).IsEqualTo(1);
        await Assert.That(received[0]).IsTypeOf<SCQuestContextFailedPacket>();
        await Assert.That(Convert.ToHexString(received[0].Write(new PacketStream()).GetBytes())).IsEqualTo(expected);
    }
}
