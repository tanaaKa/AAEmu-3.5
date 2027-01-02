using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Account;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Quests;
using AAEmu.Game.Models.Game.Quests.Acts;
using AAEmu.Game.Models.Game.Quests.Static;
using AAEmu.Game.Models.Game.Quests.Templates;
using AAEmu.Game.Models.Game.Skills.Static;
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

    [Test]
    [Arguments(29, 30, 100, false)]
    [Arguments(30, 30, 100, true)]
    [Arguments(24, 8, 24, true)]
    [Arguments(25, 8, 24, false)]
    [Arguments(55, 99, 100, false)] // Switched off
    [Arguments(1, 0, 0, true)]
    public async Task AddQuest_LevelOfTheCharacter_HasToFitTheQuest(int level, int minLevel, int maxLevel, bool expected)
    {
        using var managers = new SingletonScope();
        var owner = OwnerOfQuestTen(managers, _ => { });
        owner.Level = (byte)level;
        var template = (QuestTemplate)QuestManager.Instance.GetTemplate(10);
        template.MinLevel = (byte)minLevel;
        template.MaxLevel = (byte)maxLevel;

        await Assert.That(owner.Quests.AddQuest(10)).IsEqualTo(expected);
        await Assert.That(owner.Quests.HasQuest(10)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task StartingAQuest_LevelTooLow_GetsTheAnswerOfTheClientsOwnCheck(bool fromItem)
    {
        using var managers = new SingletonScope();
        var received = new List<GamePacket>();
        var owner = OwnerOfQuestTen(managers, received.Add);
        owner.Level = 29;
        ((QuestTemplate)QuestManager.Instance.GetTemplate(10)).MinLevel = 30;

        var accepted = fromItem ? owner.Quests.AddQuestFromItem(10, Letter) : owner.Quests.AcceptRequestedQuest(10, 0, 0, 0);

        await Assert.That(accepted).IsFalse();
        await Assert.That(received.Count).IsEqualTo(1);
        await Assert.That(Convert.ToHexString(received[0].Write(new PacketStream()).GetBytes())).IsEqualTo("0A00000009");
    }

    [Test]
    [Arguments(29, false, SkillResult.UrkLevel, 0)]
    [Arguments(30, false, SkillResult.Success, 0)]
    [Arguments(41, false, SkillResult.Failure, 1)]
    [Arguments(30, true, SkillResult.Failure, 1)]
    public async Task CheckStartFromItem_QuestCannotStart_RefusesTheItemBeforeItIsUsed(int level, bool hasQuest, SkillResult expected, int messages)
    {
        using var managers = new SingletonScope();
        var received = new List<GamePacket>();
        var owner = OwnerOfQuestTen(managers, received.Add);
        var template = (QuestTemplate)QuestManager.Instance.GetTemplate(10);
        template.MinLevel = 30;
        template.MaxLevel = 40;
        owner.Level = (byte)level;
        if (hasQuest)
            owner.Quests.AddQuest(10);
        received.Clear();

        await Assert.That(owner.Quests.CheckStartFromItem(10)).IsEqualTo(expected);
        await Assert.That(received.OfType<SCQuestContextFailedPacket>().Count()).IsEqualTo(messages);
        await Assert.That(owner.Quests.HasQuest(10)).IsEqualTo(hasQuest);
    }

    [Test]
    public async Task AddQuest_NewQuest_StartsWithAStatusTheClientTracks()
    {
        using var managers = new SingletonScope();
        byte[] started = null;
        var owner = OwnerOfQuestTen(managers, packet =>
        {
            // The server writes a packet while it is sent, later the quest has moved on
            if (packet is SCQuestContextStartedPacket)
                started = packet.Write(new PacketStream()).GetBytes();
        });

        var accepted = owner.Quests.AddQuest(10);

        await Assert.That(accepted).IsTrue();
        var templateAt = started.AsSpan().IndexOf(new byte[] { 10, 0, 0, 0 });
        await Assert.That((QuestStatus)started[templateAt + 4]).IsEqualTo(QuestStatus.Progress);
    }

    [Test]
    public async Task AddQuest_SameQuestIsStillStarting_StartsOnce()
    {
        using var managers = new SingletonScope();
        CharacterMock owner = null;
        var starts = 0;
        var again = new List<bool>();
        owner = OwnerOfQuestTen(managers, packet =>
        {
            if (packet is SCQuestContextStartedPacket && ++starts < 3)
                again.Add(Task.Run(() => owner.Quests.AddQuest(10)).Result);
        });

        var accepted = owner.Quests.AddQuest(10);

        await Assert.That(accepted).IsTrue();
        await Assert.That(starts).IsEqualTo(1);
        await Assert.That(again.Count).IsEqualTo(1);
        await Assert.That(again[0]).IsFalse();
        await Assert.That(owner.Quests.ActiveQuests.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(true, false, true, true)] // The elk calf of quest 3840 after a restart
    [Arguments(false, false, true, false)]
    [Arguments(true, true, true, false)]
    [Arguments(true, false, false, false)]
    public async Task IsLeftover_OnlyForPacksThatAFinishedQuestShouldHaveTaken(bool finished, bool active, bool cleanup, bool expected)
    {
        using var managers = new SingletonScope();
        var owner = OwnerOfQuestTen(managers, _ => { });
        var template = new QuestTemplate { Id = 11 };
        var supply = new QuestComponentTemplate(template) { Id = 30, KindId = QuestComponentKind.Supply };
        supply.ActTemplates.Add(new QuestActSupplyItem(supply) { ItemId = TradePack, Cleanup = cleanup });
        template.Components[30] = supply;
        if (finished)
        {
            var completed = new CompletedQuest(0);
            completed.Body.Set(11, true);
            SingletonScope.SetField(owner.Quests, "<CompletedQuests>k__BackingField", new Dictionary<uint, CompletedQuest> { [0] = completed });
        }
        if (active)
        {
            var quest = (Quest)RuntimeHelpers.GetUninitializedObject(typeof(Quest));
            quest.Template = template;
            owner.Quests.ActiveQuests[11] = quest;
        }

        await Assert.That(owner.Quests.IsLeftover(TradePack, [template])).IsEqualTo(expected);
        await Assert.That(owner.Quests.IsLeftover(Letter, [template])).IsFalse();
    }

    private static CharacterMock OwnerOfQuestTen(SingletonScope managers, Action<GamePacket> observer)
    {
        var template = new QuestTemplate { Id = 10 };
        template.Components[20] = new QuestComponentTemplate(template) { Id = 20, KindId = QuestComponentKind.Start };
        template.Components[21] = new QuestComponentTemplate(template) { Id = 21, KindId = QuestComponentKind.Progress };
        var quests = managers.Install(new QuestManager(Mock.Of<ITaskManager>().Object, null));
        SingletonScope.SetField(quests, "_questTemplates", new Dictionary<uint, QuestTemplate> { [10] = template });
        var accounts = Mock.Of<IAccountManager>();
        accounts.GetAccountDetails(Any()).Returns(new AccountDetails());
        managers.Install(new CharacterManager(null, accounts.Object, null, null, null, null, null, null, null, null, null, null));
        managers.Install(new TaskManager(null));
        managers.Install(new SkillManager(null, null));
        managers.Install(new WorldManager(null, null, null, null, null));

        var owner = new CharacterMock { Id = 1, Name = "Ash" };
        owner.Quests = new CharacterQuests(owner);
        owner.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = observer });
        return owner;
    }
}
