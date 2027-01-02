using System.Runtime.CompilerServices;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Core.Packets;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Models.Game.Items;

[NotInParallel]
public class SlotLocksTests
{
    private const ulong Purse = 77;
    private static readonly DateTime s_now = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly SingletonScope _managers = new();
    private readonly List<GamePacket> _sent = [];
    private Listener _player;

    [Before(Test)]
    public void Setup()
    {
        var items = _managers.Install(new ItemManager(null, null, null, null, null, null));
        SingletonScope.SetField(items, "_config", new ItemConfig { DurabilityRepairCostFactor = 0 });
        SingletonScope.SetField(items, "_grades", new Dictionary<int, GradeTemplate> { [0] = new() });
        _managers.Install(new WorldManager(null, null, null, null, null));

        _player = new Listener(Note) { Id = 1, ObjId = 100, AccountId = 7 };
        _player.Connection = new GameConnection(new BotSession { SkipEncoding = true, PacketObserver = Note }) { ActiveChar = _player };
        _player.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        var bag = new ItemContainer(0, SlotType.Inventory, false, null) { ContainerSize = 5 };
        typeof(Inventory).GetProperty(nameof(Inventory.Bag))!.SetValue(_player.Inventory, bag);
        bag.Items.Add(new Item(0, Purse, new ItemTemplate { Id = 29203, MaxCount = 1000 }, 5) { SlotType = SlotType.Inventory, Slot = 3, HoldingContainer = bag });
        bag.Items.Add(new Item(0, 78, new ItemTemplate { Id = 500, MaxCount = 1 }, 1) { SlotType = SlotType.Inventory, Slot = 1, HoldingContainer = bag });
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    public async Task ReleaseForgotten_ItemFromAStack_FreesEverySlotButItsOwn()
    {
        SlotLocks.ReleaseForgotten(_player, Purse, s_now);

        var freed = Freed();
        await Assert.That(freed.Where(slot => slot.Type == SlotType.Inventory).Select(slot => (int)slot.Slot)).IsEquivalentTo(new[] { 0, 1, 2, 4 });
        await Assert.That(freed).Contains((SlotType.System, (byte)0));
        await Assert.That(freed).Contains((SlotType.AaPoint, (byte)0));
        await Assert.That(freed).Contains((SlotType.AutoUseAaPoint, (byte)0));
    }

    [Test]
    [Arguments(78ul)]
    [Arguments(999ul)]
    public async Task ReleaseForgotten_SingleOrUnknownItem_SendsNothing(ulong itemId)
    {
        SlotLocks.ReleaseForgotten(_player, itemId, s_now);

        await Assert.That(_sent.Count).IsEqualTo(0);
    }

    [Test]
    [Arguments(3, 1)]
    [Arguments(10, 2)]
    public async Task ReleaseForgotten_UsedAgain_WaitsTenSeconds(int seconds, int releases)
    {
        SlotLocks.ReleaseForgotten(_player, Purse, s_now);
        SlotLocks.ReleaseForgotten(_player, Purse, s_now.AddSeconds(seconds));

        await Assert.That(Freed().Count(slot => slot.Type == SlotType.System)).IsEqualTo(releases);
    }

    [Test]
    public async Task UnlockPacket_IsTypeThenIndex()
    {
        var bytes = new SCUnlockCurrencySlotPacket(SlotType.Inventory, 4).Write(new PacketStream()).GetBytes();

        await Assert.That(Convert.ToHexString(bytes)).IsEqualTo("0204");
    }

    [Test]
    public async Task DoRepair_NothingToRepair_FreesTheMoneyAndTheItem()
    {
        var item = _player.Inventory.Bag.Items[1];

        _player.DoRepair([item, null]);

        await Assert.That(Freed()).IsEquivalentTo(new[] { (SlotType.System, (byte)0), (SlotType.Inventory, (byte)1) });
    }

    [Test]
    public async Task RunEffects_EffectFails_StillEndsTheSkill()
    {
        var skill = new Skill(new SkillTemplate { Id = 23136, Effects = [] }) { TlId = 12 };

        // Without a target the effects cannot be applied
        await Assert.That(() => skill.RunEffects(_player, new SkillItem(), null, null, null)).ThrowsException();

        await Assert.That(_sent.OfType<SCSkillEndedPacket>().Count()).IsEqualTo(1);
        await Assert.That((int)skill.TlId).IsEqualTo(0);
    }

    private void Note(GamePacket packet)
    {
        if (packet is CompressedGamePackets many)
            _sent.AddRange(many.Packets);
        else
            _sent.Add(packet);
    }

    private List<(SlotType Type, byte Slot)> Freed() => _sent.OfType<SCUnlockCurrencySlotPacket>()
        .Select(packet => packet.Write(new PacketStream()).GetBytes()).Select(bytes => ((SlotType)bytes[0], bytes[1])).ToList();

    private sealed class Listener(Action<GamePacket> note) : Character(null)
    {
        public override void BroadcastPacket(GamePacket packet, bool self) => note(packet);
    }
}
