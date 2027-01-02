using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.World;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Packets.C2G;

[NotInParallel]
public class CSSellItemsPacketTests
{
    private const uint Merchant = 70;

    private readonly SingletonScope _managers = new();
    private readonly List<string> _freed = [];
    private Character _seller;

    [Before(Test)]
    public void Setup()
    {
        var items = _managers.Install(new ItemManager(null, null, null, null, null, null));
        SingletonScope.SetField(items, "_grades", new Dictionary<int, GradeTemplate> { [0] = new() { Grade = 0, RefundMultiplier = 100 } });
        SingletonScope.SetField(items, "_removedItems", new List<ulong>());

        var world = new WorldInstance(new WorldTemplate(), 0, true, 1);
        // This world has no runtime services for its finalizer to shut down
        GC.SuppressFinalize(world);
        var worlds = _managers.Install(new WorldManager(null, null, null, null, null));
        SingletonScope.SetField(worlds, "_worlds", new ConcurrentDictionary<uint, WorldInstance> { [world.Id] = world });
        world.SetNpc(Merchant, new Npc { ObjId = Merchant, Template = new NpcTemplate { Merchant = true } });

        _seller = new Character(null) { Id = 37, ObjId = 45, AccountId = 7, ParentWorld = world };
        _seller.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = Note }) { ActiveChar = _seller };
        _seller.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        var bag = new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 20 };
        SingletonScope.SetField(_seller.Inventory, "<Bag>k__BackingField", bag);
        _seller.BuyBackItems = new ItemContainer(0, SlotType.None, false, null);
        for (var i = 0; i < 4; i++)
            bag.Items.Add(new Item(0, 100ul + (ulong)i, new ItemTemplate { Id = 500, Sellable = true, Refund = 10, MaxCount = 100 }, i + 1) { SlotType = SlotType.Inventory, Slot = i, HoldingContainer = bag });
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    public async Task Read_SeveralItems_SellsAllOfThem()
    {
        Sell(0, 1, 3);

        await Assert.That(_seller.Inventory.Bag.Items.Select(item => item.Slot)).IsEquivalentTo(new[] { 2 });
        await Assert.That(_seller.BuyBackItems.Items.Count).IsEqualTo(3);
        await Assert.That(_seller.Money).IsEqualTo(70);
    }

    [Test]
    public async Task Read_SameItemTwice_PaysOnce()
    {
        Sell(1, 1);

        await Assert.That(_seller.BuyBackItems.Items.Count).IsEqualTo(1);
        await Assert.That(_seller.Money).IsEqualTo(20);
    }

    [Test]
    [Arguments(true, "0202")]
    [Arguments(false, "0201 0202")]
    public async Task Read_ItemsThatAreNotSold_FreesTheirSlots(bool merchant, string freed)
    {
        _seller.ParentWorld.GetNpc(Merchant).Template.Merchant = merchant;
        _seller.Inventory.Bag.GetItemBySlot(2).Template.Sellable = false;

        Sell(1, 2);

        await Assert.That(string.Join(' ', _freed)).IsEqualTo(freed);
        await Assert.That(_seller.BuyBackItems.Items.Count).IsEqualTo(merchant ? 1 : 0);
    }

    private void Note(GamePacket packet)
    {
        if (packet is CompressedGamePackets many)
            _freed.AddRange(many.Packets.OfType<SCUnlockCurrencySlotPacket>().Select(unlock => Convert.ToHexString(unlock.Write(new PacketStream()).GetBytes())));
    }

    private void Sell(params int[] slots)
    {
        var stream = new PacketStream();
        stream.WriteBc(Merchant);
        stream.WriteBc(0);
        stream.Write((byte)slots.Length);
        foreach (var slot in slots)
        {
            stream.Write((byte)SlotType.Inventory);
            stream.Write((byte)slot);
            stream.Write(100ul + (ulong)slot);
            stream.Write((uint)slot + 1);
            stream.Write(0L);
            stream.Write(0u);
            stream.Write(0u);
            stream.Write(0u);
        }

        stream.Pos = 0;
        new CSSellItemsPacket { Connection = _seller.Connection }.Read(stream);
    }
}
