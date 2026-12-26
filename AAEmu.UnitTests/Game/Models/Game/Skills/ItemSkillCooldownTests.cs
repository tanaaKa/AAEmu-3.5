using System.Collections.Concurrent;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.Id;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;
using AAEmu.UnitTests.Utils;
using AAEmu.UnitTests.Utils.Mocks;

namespace AAEmu.UnitTests.Game.Models.Game.Skills;

[NotInParallel]
public class ItemSkillCooldownTests
{
    private const uint PotionSkill = 15000;

    private readonly SingletonScope _managers = new();
    private WorldInstance _world;

    [Before(Test)]
    public void Setup()
    {
        // The caster of an item skill looks its item up
        var items = _managers.Install(new ItemManager(null, Mock.Of<IItemIdManager>().Object, null, null, null, null));
        SingletonScope.SetField(items, "_allItems", new Dictionary<ulong, Item>());

        _world = new WorldInstance(new WorldTemplate(), 0, true, 1);
        // This world has no runtime services for its finalizer to shut down
        GC.SuppressFinalize(_world);
        var worlds = _managers.Install(new WorldManager(null, null, null, null, null));
        SingletonScope.SetField(worlds, "_worlds", new ConcurrentDictionary<uint, WorldInstance> { [_world.Id] = _world });
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    public async Task Use_PotionStillCoolingDown_IsRefused()
    {
        var character = new CharacterMock { ObjId = 1, Hp = 100, ParentWorld = _world };
        character.Cooldowns.AddCooldown(PotionSkill, 60_000);

        await Assert.That(DrinkPotion(character)).IsEqualTo(SkillResult.CooldownTime);
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, true)]
    public async Task Use_PotionReadyOrCooldownsIgnored_IsNotStoppedByACooldown(bool coolingDown, bool ignoresCooldowns)
    {
        var character = new CharacterMock { ObjId = 1, Hp = 100, ParentWorld = _world, IgnoreSkillCooldowns = ignoresCooldowns };
        if (coolingDown)
            character.Cooldowns.AddCooldown(PotionSkill, 60_000);

        await Assert.That(DrinkPotion(character)).IsNotEqualTo(SkillResult.CooldownTime);
    }

    [Test]
    public async Task Use_MonsterWithARecordedCooldown_IsLeftToItsOwnRules()
    {
        var monster = new Npc { ObjId = 2, Hp = 100, ParentWorld = _world };
        monster.Cooldowns.AddCooldown(PotionSkill, 60_000);
        var skill = new Skill(Template());

        var result = skill.Use(monster, new SkillCasterUnit(monster.ObjId), new SkillCastUnitTarget(77), null, false, out _);

        await Assert.That(result).IsNotEqualTo(SkillResult.CooldownTime);
    }

    // The target doesn't exist, so a cast that gets past the cooldown ends there
    private static SkillResult DrinkPotion(Character character) =>
        new Skill(Template()).Use(character, new SkillItem(character.ObjId, 5, 100), new SkillCastUnitTarget(77), null, false, out _);

    private static SkillTemplate Template() =>
        new() { Id = PotionSkill, CooldownTime = 60_000, TargetType = SkillTargetType.AnyUnit };
}
