using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.World;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

[NotInParallel]
public class CSCreateDoodadPacketTests
{
    private const uint PlantSkill = 700;
    private const uint SeedTemplate = 100;
    private const uint Crop = 4000;
    private const ulong SeedId = 9;

    private readonly SingletonScope _managers = new();
    private readonly List<GamePacket> _received = [];
    private readonly ConcurrentDictionary<uint, House> _houses = [];
    private Character _planter;

    [Before(Test)]
    public void Setup()
    {
        var skills = _managers.Install(new SkillManager(null, null));
        SingletonScope.SetField(skills, "_skills", new Dictionary<uint, SkillTemplate>
        {
            [PlantSkill] = new() { Id = PlantSkill, ConsumeLaborPower = 10 }
        });
        var items = _managers.Install(new ItemManager(null, null, null, null, null, null));
        SingletonScope.SetField(items, "_itemDoodadTemplates", new Dictionary<uint, ItemDoodadTemplate>
        {
            [Crop] = new() { DoodadId = Crop, ItemIds = [SeedTemplate] }
        });
        var housing = _managers.Install(new HousingManager(null, null, null, null, null, null, null, null, null, null, null, null, null, null));
        SingletonScope.SetField(housing, "_houses", _houses);
        _managers.Install(new NameManager());
        // Without anything to work with, this one throws as soon as a doodad is really made
        _managers.Install(new DoodadManager(null, null, null, null, null));

        var world = new WorldInstance(new WorldTemplate(), 0, true, 1);
        // This world has no runtime services for its finalizer to shut down
        GC.SuppressFinalize(world);
        var worlds = _managers.Install(new WorldManager(null, null, null, null, null));
        SingletonScope.SetField(worlds, "_worlds", new ConcurrentDictionary<uint, WorldInstance> { [world.Id] = world });

        var subZones = Mock.Of<ISubZoneManager>();
        subZones.GetSubZoneByPosition(Any<WorldTemplate>(), Any<System.Numerics.Vector3>()).Returns([]);
        _managers.Install(new PublicFarmManager(null, null, subZones.Object)).Load();

        _planter = new Character(null) { Id = 37, ObjId = 45, AccountId = 7, ParentWorld = world };
        _planter.Actability = new CharacterActability(_planter);
        _planter.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = _received.Add }) { ActiveChar = _planter };
        _planter.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        var bag = new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 20 };
        SingletonScope.SetField(_planter.Inventory, "<Bag>k__BackingField", bag);
        SingletonScope.SetField(_planter.Inventory, "<_itemContainers>k__BackingField", new Dictionary<SlotType, ItemContainer> { [SlotType.Inventory] = bag });
        bag.Items.Add(new Item(0, SeedId, new ItemTemplate { Id = SeedTemplate, UseSkillId = PlantSkill }, 1) { SlotType = SlotType.Inventory });
        SetLabor(100);
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    [Arguments(0ul)]
    [Arguments(12345ul)]
    public async Task Read_ItemThePlayerDoesNotHave_PlacesNothing(ulong itemId)
    {
        Plant(itemId);

        await Assert.That(_received.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Read_ObjectTheItemDoesNotPlace_PlacesNothing()
    {
        // The empty doodad manager would throw if the request got that far
        Plant(SeedId, Crop + 1);

        await Assert.That(_received.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Read_NotEnoughLabor_IsRefused()
    {
        SetLabor(9);

        Plant(SeedId);

        await Assert.That(Errors()).IsEquivalentTo(new[] { ErrorMessageType.LaborPowerNeeded });
    }

    [Test]
    public async Task Read_PropertyOfSomebodyElse_IsRefused()
    {
        _houses[1] = new House { IsBeingLoadedFromDb = true, OwnerId = 99, Template = new HousingTemplate { GardenRadius = 20 }, Permission = HousingPermission.Private, CurrentStep = -1 };

        Plant(SeedId);

        await Assert.That(Errors()).IsEquivalentTo(new[] { ErrorMessageType.NoPerm });
    }

    [Test]
    public async Task Read_EverythingInOrder_GoesOnToPlaceIt()
    {
        SetLabor(10);

        // The empty doodad manager gives up at once, which shows that the request got that far
        await Assert.That(() => Plant(SeedId)).Throws<NullReferenceException>();
        await Assert.That(Errors()).IsEmpty();
    }

    private void Plant(ulong itemId, uint doodadId = Crop)
    {
        var stream = new PacketStream();
        stream.Write(doodadId);
        stream.Write(Helpers.ConvertLongX(5f));
        stream.Write(Helpers.ConvertLongY(5f));
        stream.Write(100f);
        stream.Write(0f);
        stream.Write(1f);
        stream.Write(itemId);
        new CSCreateDoodadPacket { Connection = _planter.Connection }.Read(new PacketStream(stream.GetBytes()));
    }

    private List<ErrorMessageType> Errors() =>
        _received.OfType<SCErrorMsgPacket>()
            .Select(packet => (ErrorMessageType)(short)typeof(SCErrorMsgPacket)
                .GetField("_errorMessage1", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(packet)!)
            .ToList();

    // The property writes to the account in the database
    private void SetLabor(short labor) => SingletonScope.SetField(_planter, "_laborPower", labor);
}
