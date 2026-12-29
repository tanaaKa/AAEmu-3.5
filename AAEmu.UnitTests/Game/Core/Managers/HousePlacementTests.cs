using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Managers;

[NotInParallel]
public class HousePlacementTests
{
    private const uint DesignItem = 500;
    private const uint OtherItem = 501;
    private const uint Design = 172;
    private const uint UnknownDesign = 173;

    private readonly SingletonScope _managers = new();
    private readonly List<GamePacket> _received = [];
    private readonly Dictionary<ulong, Item> _items = [];
    private readonly ItemContainer _bag = new(0, SlotType.Inventory, false, null) { ContainerSize = 20 };
    private Character _owner;
    private HousingManager _housing;

    [Before(Test)]
    public void Setup()
    {
        var items = _managers.Install(new ItemManager(null, Mock.Of<AAEmu.Game.Core.Managers.Id.IItemIdManager>().Object, null, null, null, null));
        SingletonScope.SetField(items, "_allItems", _items);
        SingletonScope.SetField(items, "_templates", new Dictionary<uint, ItemTemplate>());
        SingletonScope.SetField(items, "_removedItems", new List<ulong>());
        var skills = _managers.Install(new SkillManager(null, null));
        SingletonScope.SetField(skills, "_skillReagents", new Dictionary<uint, SkillReagent>());
        SingletonScope.SetField(skills, "_skillProducts", new Dictionary<uint, SkillProduct>());
        var data = _managers.Install(new HousingGameData());
        SingletonScope.SetField(data, "_housingItemHousings", new List<HousingItemHousings>
        {
            new() { Item_Id = DesignItem, Design_Id = Design },
            new() { Item_Id = DesignItem, Design_Id = UnknownDesign }
        });
        SingletonScope.SetField(data, "_housingTemplates", new Dictionary<uint, HousingTemplate> { [Design] = new() { Id = Design } });
        _managers.Install(new NameManager());
        _managers.Install(new QuestManager(null, null));
        _managers.Install(new AchievementManager());
        _housing = _managers.Install(new HousingManager(null, null, null, null, null, null, null, null, null, null, null, null, null, null));

        _owner = new Character(null) { Id = 37, ObjId = 45, AccountId = 7, ConditionChance = true };
        _owner.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = _received.Add }) { ActiveChar = _owner };
        _owner.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SingletonScope.SetField(_owner.Inventory, "<Bag>k__BackingField", _bag);
        SingletonScope.SetField(_owner.Inventory, "<_itemContainers>k__BackingField", new Dictionary<SlotType, ItemContainer> { [SlotType.Inventory] = _bag });
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    public async Task AddHousePacket_NamesTheOwnerFirstAndTheBuildingAfterThePlace()
    {
        var house = new House { TlId = 3, ObjId = 0x010203, AccountId = 7, OwnerId = 37, TemplateId = Design, Name = "Hut" };
        house.Transform.Local.SetPosition(5f, 6f, 7f);

        var stream = new SCAddHousePacket([house]).Write(new PacketStream());
        stream.Rollback();

        await Assert.That(stream.ReadByte()).IsEqualTo((byte)1);
        await Assert.That(stream.ReadUInt16()).IsEqualTo((ushort)3);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(37u);
        await Assert.That(stream.ReadBc()).IsEqualTo(0x010203u);
        await Assert.That(stream.ReadUInt64()).IsEqualTo(7ul);
        await Assert.That(stream.ReadString()).IsEqualTo("");
        await Assert.That(Helpers.ConvertLongX(stream.ReadInt64())).IsEqualTo(5f);
        await Assert.That(Helpers.ConvertLongY(stream.ReadInt64())).IsEqualTo(6f);
        await Assert.That(stream.ReadSingle()).IsEqualTo(7f);
        await Assert.That(stream.ReadUInt32()).IsEqualTo(Design);
    }

    [Test]
    public async Task HouseComingIntoView_IsNotPutOnTheListOfOwnHouses()
    {
        new House { TlId = 3, ObjId = 90, OwnerId = 99, TemplateId = Design }.AddVisibleObject(_owner);

        await Assert.That(_received.OfType<SCAddHousePacket>()).IsEmpty();
        await Assert.That(_received.OfType<SCUnitStatePacket>().Count()).IsEqualTo(1);
        await Assert.That(_received.OfType<SCHouseStatePacket>().Count()).IsEqualTo(1);
    }

    [Test]
    [Arguments(OtherItem, Design, ErrorMessageType.BagInvalidItem)]
    [Arguments(DesignItem, UnknownDesign, ErrorMessageType.InvalidHouseInfo)]
    public async Task Build_ThatCannotWork_KeepsTheItem(uint itemTemplate, uint design, ErrorMessageType error)
    {
        var item = AddItem(itemTemplate);

        _housing.Build(_owner.Connection, design, 5f, 6f, 7f, 0f, item.Id, 0, 0, false);

        await Assert.That(item.Count).IsEqualTo(2);
        await Assert.That(_received.OfType<SCErrorMsgPacket>().Count()).IsEqualTo(1);
        await Assert.That(SingleError()).IsEqualTo(error);
    }

    [Test]
    [Arguments(DesignItem, 2)]
    [Arguments(OtherItem, 1)]
    public async Task SkillWithoutEffects_DoesNotUseUpADesign(uint itemTemplate, int left)
    {
        var item = AddItem(itemTemplate);
        var skill = new Skill(new SkillTemplate { Id = 17494, Effects = [] });

        skill.ApplyEffects(_owner, new SkillItem(_owner.ObjId, item.Id, item.TemplateId), _owner, new SkillCastUnitTarget(_owner.ObjId), null);

        await Assert.That(item.Count).IsEqualTo(left);
    }

    private ErrorMessageType SingleError()
    {
        var stream = _received.OfType<SCErrorMsgPacket>().Single().Write(new PacketStream());
        stream.Rollback();
        return (ErrorMessageType)stream.ReadInt16();
    }

    private Item AddItem(uint templateId)
    {
        var item = new Item(0, templateId, new ItemTemplate { Id = templateId, UseSkillAsReagent = true }, 2)
        {
            OwnerId = _owner.Id, SlotType = SlotType.Inventory, HoldingContainer = _bag
        };
        _bag.Items.Add(item);
        _items.Add(item.Id, item);
        return item;
    }
}
