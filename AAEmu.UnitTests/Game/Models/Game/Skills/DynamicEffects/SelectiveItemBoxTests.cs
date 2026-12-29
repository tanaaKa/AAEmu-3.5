using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills.DynamicEffects;
using AAEmu.UnitTests.Utils.Mocks;
using Newtonsoft.Json.Linq;

namespace AAEmu.UnitTests.Game.Models.Game.Skills.DynamicEffects;

[NotInParallel]
public class SelectiveItemBoxTests
{
    private const uint CrateId = 9000062;
    private const uint CrateSkillId = 9000033;
    private const uint BowId = 9000046;
    private const uint SwordId = 9000057;
    private const byte CrateSlot = 19;

    private static readonly SelectiveItem s_crate = new(JObject.Parse(
        """{ "effect": "selective_item", "select": 1, "consume_item_count": 1, "list": [{ "item": 9000046, "count": 1 }, { "item": 9000057, "count": 1 }] }"""));

    private object _itemManager;
    private object _skillManager;
    private object _questManager;

    [Before(Test)]
    public void Setup()
    {
        _itemManager = GetSingleton<ItemManager>();
        _skillManager = GetSingleton<SkillManager>();
        _questManager = GetSingleton<QuestManager>();

        var ids = 1000u;
        var itemIds = Mock.Of<IItemIdManager>();
        itemIds.GetNextId().Returns(() => ids++);
        var items = new ItemManager(Mock.Of<ISkillManager>().Object, itemIds.Object, Mock.Of<IContainerIdManager>().Object,
            Mock.Of<ILocalizationManager>().Object, Mock.Of<ITaskManager>().Object, Mock.Of<IWorldManager>().Object);
        SetField(items, "_allItems", new Dictionary<ulong, Item>());
        SetField(items, "_removedItems", new List<ulong>());
        SetField(items, "_allPersistentContainers", new Dictionary<ulong, ItemContainer>());
        SetField(items, "_templates", new Dictionary<uint, ItemTemplate>
        {
            [CrateId] = new() { Id = CrateId, MaxCount = 10, UseSkillId = CrateSkillId, FixedGrade = -1 },
            [BowId] = new() { Id = BowId, MaxCount = 1, FixedGrade = 7 },
            [SwordId] = new() { Id = SwordId, MaxCount = 1, FixedGrade = 7 }
        });
        SetSingleton(items);

        var skills = (SkillManager)RuntimeHelpers.GetUninitializedObject(typeof(SkillManager));
        var effects = new DynamicEffect();
        effects.selectiveItems.Add(CrateSkillId, s_crate);
        SetField(skills, "_dynamicEffects", effects);
        SetField(skills, "_skills", new Dictionary<uint, AAEmu.Game.Models.Game.Skills.Templates.SkillTemplate>());
        SetSingleton(skills);
        SetSingleton(new QuestManager(null, null));
    }

    [After(Test)]
    public void Cleanup()
    {
        SetSingleton((ItemManager)_itemManager);
        SetSingleton((SkillManager)_skillManager);
        SetSingleton((QuestManager)_questManager);
    }

    [Test]
    [Arguments(1u, BowId)]
    [Arguments(2u, SwordId)]
    public async Task Open_Pick_TakesOneCrateAndGivesThatItem(uint pick, uint expected)
    {
        var character = NewCharacter(crates: 3);

        var opened = SelectiveItemBox.Open(character, SlotType.Inventory, CrateSlot, [pick]);

        await Assert.That(opened).IsTrue();
        await Assert.That(CountOf(character, CrateId)).IsEqualTo(2);
        await Assert.That(CountOf(character, expected)).IsEqualTo(1);
        await Assert.That(character.Inventory.Bag.Items.Single(item => item.TemplateId == expected).Grade).IsEqualTo((byte)7);
    }

    [Test]
    [Arguments(SlotType.Inventory, 19, 0u)]
    [Arguments(SlotType.Inventory, 19, 3u)]
    [Arguments(SlotType.Inventory, 20, 1u)]
    [Arguments(SlotType.Bank, 19, 1u)]
    public async Task Open_PickOrPlaceThatDoesNotExist_KeepsTheCrate(SlotType slotType, int slot, uint pick)
    {
        var character = NewCharacter(crates: 1);

        await Assert.That(SelectiveItemBox.Open(character, slotType, (byte)slot, [pick])).IsFalse();

        await Assert.That(CountOf(character, CrateId)).IsEqualTo(1);
        await Assert.That(character.Inventory.Bag.Items.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(2, false)]
    [Arguments(1, true)]
    public async Task Open_FullBag_OnlyTheLastCrateMakesRoom(int crates, bool opened)
    {
        var character = NewCharacter(crates, size: 1);

        await Assert.That(SelectiveItemBox.Open(character, SlotType.Inventory, 0, [2])).IsEqualTo(opened);

        await Assert.That(CountOf(character, CrateId)).IsEqualTo(opened ? 0 : crates);
        await Assert.That(CountOf(character, SwordId)).IsEqualTo(opened ? 1 : 0);
    }

    [Test]
    public async Task Open_LevelTooLow_KeepsTheCrate()
    {
        var character = NewCharacter(crates: 1);
        ItemManager.Instance.GetTemplate(CrateId).LevelRequirement = 50;

        await Assert.That(SelectiveItemBox.Open(character, SlotType.Inventory, CrateSlot, [1])).IsFalse();
        await Assert.That(CountOf(character, CrateId)).IsEqualTo(1);
    }

    [Test]
    public async Task Open_ItemTheCharacterMayNotHaveTwice_KeepsTheCrate()
    {
        var character = NewCharacter(crates: 2);
        ItemManager.Instance.GetTemplate(SwordId).PickupLimit = 1;

        await Assert.That(SelectiveItemBox.Open(character, SlotType.Inventory, CrateSlot, [2])).IsTrue();
        await Assert.That(SelectiveItemBox.Open(character, SlotType.Inventory, CrateSlot, [2])).IsFalse();

        await Assert.That(CountOf(character, CrateId)).IsEqualTo(1);
        await Assert.That(CountOf(character, SwordId)).IsEqualTo(1);
    }

    [Test]
    public async Task Choose_MorePicksThanAllowed_GivesNothing()
    {
        await Assert.That(SelectiveItemBox.Choose(s_crate, [1, 2])).IsNull();
        await Assert.That(SelectiveItemBox.Choose(s_crate, [])).IsNull();
        await Assert.That(SelectiveItemBox.Choose(null, [1])).IsNull();
        await Assert.That(SelectiveItemBox.Choose(s_crate, [2])!.Single().Item).IsEqualTo((ulong)SwordId);
    }

    private static Character NewCharacter(int crates, int size = 50)
    {
        var character = new CharacterMock { Id = 111, Level = 30, Hp = 100 };
        character.Connection = new GameConnection(new BotSession { SkipEncoding = true }) { ActiveChar = character };
        var bag = new ItemContainer(character.Id, SlotType.Inventory, false, character) { Owner = character, ContainerSize = size };
        var inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SetField(inventory, "<Bag>k__BackingField", bag);
        character.Inventory = inventory;

        var crate = new Item(1, ItemManager.Instance.GetTemplate(CrateId), crates)
        {
            SlotType = SlotType.Inventory,
            Slot = size > CrateSlot ? CrateSlot : 0,
            HoldingContainer = bag,
            OwnerId = character.Id
        };
        ItemManager.Instance.AddItem(crate);
        bag.Items.Add(crate);
        bag.UpdateFreeSlotCount();
        return character;
    }

    private static int CountOf(Character character, uint templateId)
    {
        return character.Inventory.Bag.Items.Where(item => item.TemplateId == templateId).Sum(item => item.Count);
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)!.SetValue(target, value);
    }

    private static object GetSingleton<T>() where T : class
    {
        return typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
    }

    private static void SetSingleton<T>(T instance) where T : class
    {
        typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, instance);
    }
}
