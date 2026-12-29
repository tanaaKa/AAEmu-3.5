using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Models;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Effects.Enums;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Models.Tasks.Skills;
using AAEmu.UnitTests.Game.Core.Managers;
using AAEmu.UnitTests.Utils;

using GameTask = AAEmu.Game.Models.Tasks.Task;

namespace AAEmu.UnitTests.Game.Models.Game.Skills;

/// <summary>
/// Uses food and potions with the data of the game, from the item to the last tick
/// </summary>
[NotInParallel]
public sealed class FoodAndPotionTests
{
    private const uint ItemId = 900;

    private readonly SingletonScope _scope = new();
    private readonly TaskManager _tasks = new(null);
    private readonly Eater _eater = new() { ObjId = 201, Hp = 1 };
    private readonly ItemTemplate _item = new() { Id = ItemId };
    private Item _meal;

    [Before(Test)]
    public void Setup()
    {
        _scope.Install(SkillManagerLoadTests.GetLoadedManager());
        _scope.Install(new QuestManager(null, null));
        _scope.Install(_tasks);
        _scope.Install(new EffectTaskManager(_tasks));
        var items = _scope.Install(new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null));
        SingletonScope.SetField(items, "_templates", new Dictionary<uint, ItemTemplate> { [ItemId] = _item });
        SingletonScope.SetField(items, "_removedItems", new List<ulong>());
        var bag = new ItemContainer(0, SlotType.Inventory, false, null);
        _meal = new Item(0, 77, _item, 5) { SlotType = SlotType.Inventory, HoldingContainer = bag };
        bag.Items.Add(_meal);
        SingletonScope.SetField(items, "_allItems", new Dictionary<ulong, Item> { [_meal.Id] = _meal });
        _eater.Inventory = (Inventory)RuntimeHelpers.GetUninitializedObject(typeof(Inventory));
        SingletonScope.SetField(_eater.Inventory, "<Bag>k__BackingField", bag);
        SingletonScope.SetField(_eater.Inventory, "<_itemContainers>k__BackingField",
            new Dictionary<SlotType, ItemContainer> { [SlotType.Inventory] = bag });
        using (var compact = SkillManagerLoadTests.OpenSourceConnection("compact.sqlite3"))
        using (var server = SkillManagerLoadTests.OpenSourceConnection("compact.server.table.sqlite3"))
            _scope.Install(new BuffGameData()).Load(compact, server);
        var models = _scope.Install(new ModelManager());
        SingletonScope.SetField(models, "_modelTypes", new Dictionary<uint, ModelType>());
        var world = new WorldInstance(new WorldTemplate(), 0, true, 0);
        var worlds = _scope.Install(new WorldManager(null, null, null, null, null));
        SingletonScope.SetField(worlds, "_worlds", new ConcurrentDictionary<uint, WorldInstance> { [world.Id] = world });
        _eater.Actability = new CharacterActability(_eater);
        _eater.ParentWorld = world;
        world.AddObject(_eater);
    }

    [After(Test)]
    public void Cleanup()
    {
        _eater.Buffs.CancelAllEffectTasks();
        _scope.Dispose();
    }

    [Test]
    // Hardtack, "Restores 1,606 Health over 5 seconds"
    [Arguments(35238u, 10, 14, 5, 1605, 0)]
    [Arguments(35238u, 10, 10, 5, 1605, 0)]
    [Arguments(35238u, 20, 55, 5, 2675, 0)]
    // Savory Soup, "Restores 1,160 Mana over 5 seconds"
    [Arguments(35239u, 10, 14, 5, 0, 1160)]
    [Arguments(35239u, 10, 55, 5, 0, 1160)]
    // Veiled Flame, 510 at once and 51 every second for 10 seconds
    [Arguments(35234u, 10, 14, 10, 1020, 0)]
    // Mage's Vapor, 308 at once and 31 every second for 10 seconds
    [Arguments(35235u, 10, 14, 10, 0, 618)]
    public async Task FoodAndPotionsRestoreByTheirOwnLevel(uint skillId, int itemLevel, int playerLevel, int ticks, int health, int mana)
    {
        _item.Level = itemLevel;
        _eater.Level = (byte)playerLevel;

        Consume(skillId);
        var done = RunTicks();

        await Assert.That(done).IsEqualTo(ticks);
        await Assert.That(_eater.Hp).IsEqualTo(1 + health);
        await Assert.That(_eater.Mp).IsEqualTo(mana);
    }

    [Test]
    public async Task SkillsOfAPlayerStillGoByTheLevelOfThePlayer()
    {
        _eater.Level = 14;
        var fitting = new RecordedEffect();
        var tooHigh = new RecordedEffect();
        var skill = new Skill(new SkillTemplate { Id = 10645, Effects = [MakeEffect(fitting, 5, 14), MakeEffect(tooHigh, 15, 24)] });
        _item.Level = 20;

        skill.ApplyEffects(_eater, new SkillItem(_eater.ObjId, _meal.Id, ItemId), _eater,
            new SkillCastUnitTarget(_eater.ObjId), null);

        await Assert.That(fitting.Applications).IsEqualTo(1);
        await Assert.That(tooHigh.Applications).IsEqualTo(0);
        await Assert.That(skill.ItemLevel).IsNull();
    }

    private void Consume(uint skillId)
    {
        var skill = new Skill(SkillManager.Instance.GetSkillTemplate(skillId));
        skill.ApplyEffects(_eater, new SkillItem(_eater.ObjId, _meal.Id, ItemId), _eater,
            new SkillCastUnitTarget(_eater.ObjId), new SkillObject());
    }

    private int RunTicks()
    {
        var queue = (ConcurrentDictionary<uint, GameTask>)typeof(TaskManager)
            .GetField("_queue", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_tasks)!;
        var casts = 0;
        for (var i = 0; i < 50 && queue.Values.FirstOrDefault(task => task is DispelTask or UseSkillTask) is { } next; i++)
        {
            queue.TryRemove(next.Id, out _);
            next.Execute();
            if (next is UseSkillTask)
                casts++;
        }

        return casts;
    }

    private static SkillEffect MakeEffect(EffectTemplate effect, byte from, byte to) => new()
    {
        ApplicationMethod = SkillEffectApplicationMethod.Target, StartLevel = from, EndLevel = to, Chance = 100, Template = effect
    };

    private sealed class RecordedEffect : EffectTemplate
    {
        public int Applications { get; private set; }
        public override bool OnActionTime => false;

        public override void Apply(BaseUnit caster, SkillCaster casterObj, BaseUnit target, SkillCastTarget targetObj,
            CastAction castObj, EffectSource source, SkillObject skillObject, DateTime time,
            AAEmu.Game.Core.Packets.CompressedGamePackets packetBuilder = null) => Applications++;
    }

    private sealed class Eater() : Character(new UnitCustomModelParams())
    {
        public override int MaxHp => 100000;
        public override int MaxMp => 100000;
        public override float HealCritical => 0;
        public override int HDps => 0;

        // The formula of the game data for players
        internal override float GetLevelDps(int level) => (level * 1.6f + 8) * 3;

        public override void BroadcastPacket(GamePacket packet, bool self)
        {
        }
    }
}
