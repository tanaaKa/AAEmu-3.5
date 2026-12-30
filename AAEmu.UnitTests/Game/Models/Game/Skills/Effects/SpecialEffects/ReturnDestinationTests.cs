using System.Collections.Concurrent;
using System.Reflection;

using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;
using Destination = AAEmu.Game.Models.Game.Portal;

namespace AAEmu.UnitTests.Game.Models.Game.Skills.Effects.SpecialEffects;

[NotInParallel]
public class ReturnDestinationTests
{
    private const int UnknownPlace = 802;

    private readonly List<(FieldInfo Field, object Previous)> _singletons = [];
    private List<Destination> _shipped;

    [Before(Test)]
    public void Setup()
    {
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "Portal", "worldgates.json"));
        if (!JsonHelper.TryDeserializeObject(json, out _shipped, out var error))
            throw error;

        var portals = new PortalManager(null, null, null, null, null, null);
        SetField(portals, "_worldGates", _shipped.ToDictionary(portal => portal.SubZoneId));
        SetField(portals, "_worldGatesKey", _shipped.ToDictionary(portal => portal.Id, portal => portal.SubZoneId));
        Install(portals);
        var worlds = new WorldManager(null, null, null, null, null);
        Install(worlds);
        Install(new SusManager(worlds));
    }

    [After(Test)]
    public void TearDown()
    {
        foreach (var (field, previous) in _singletons)
            field.SetValue(null, previous);
    }

    [Test]
    public async Task EveryDestinationHasAPlaceAndAZone()
    {
        await Assert.That(_shipped.Where(portal => portal.ZoneId == 0 || portal.X <= 0 || portal.Y <= 0 || portal.Z <= 0)).IsEmpty();
    }

    [Test]
    [Arguments(4, 10998.8f, 12095.5f, 183u)] // Pinion Portal: Marianople
    [Arguments(175, 11301.4f, 10718.1f, 207u)] // Pinion Portal: Halcyona
    [Arguments(681, 23412.5f, 27691f, 307u)] // Pinion Portal: Mistmerrow
    [Arguments(837, 7059.1f, 13587.8f, 193u)] // Sage's Teleporter, quest "Uhlant's Treachery"
    [Arguments(838, 13825.3f, 10882.9f, 186u)] // Sage's Teleporter, quest "Armored Ambassador"
    [Arguments(63, 21366.8f, 8816.6f, 158u)] // Treasure Hunter Scroll
    [Arguments(748, 25966.1f, 10017.6f, 138u)] // Rookborne Mountains Teleport Scroll
    [Arguments(829, 3397.7f, 31970.7f, 341u)] // Orchidna Teleport Scroll
    public async Task AFeatherMovesItsOwner(int returnPoint, float x, float y, uint zone)
    {
        var owner = new Traveller();

        Use(owner, returnPoint);

        await Assert.That(owner.Transform.World.Position.X).IsEqualTo(x).Within(0.1f);
        await Assert.That(owner.Transform.World.Position.Y).IsEqualTo(y).Within(0.1f);
        await Assert.That(owner.Transform.ZoneId).IsEqualTo(zone);
        await Assert.That(owner.DisabledSetPosition).IsTrue();
    }

    [Test]
    public async Task AnUnknownDestinationLeavesTheOwnerWhereTheyAre()
    {
        var owner = new Traveller();
        var before = owner.Transform;

        Use(owner, UnknownPlace);

        await Assert.That(owner.Transform).IsSameReferenceAs(before);
        await Assert.That(owner.DisabledSetPosition).IsFalse();
    }

    [Test]
    [Arguments(837, false, SkillResult.Success)]
    [Arguments(UnknownPlace, false, SkillResult.Failure)]
    [Arguments(UnknownPlace, true, SkillResult.Success)]
    [Arguments(0, false, SkillResult.Success)]
    public async Task AnItemWithAnUnknownDestinationIsKept(int returnPoint, bool inDungeon, SkillResult expected)
    {
        var owner = new Traveller();
        if (inDungeon)
            owner.MainWorldPosition = owner.Transform.Clone(owner);
        var teleport = new SpecialEffect { SpecialEffectTypeId = SpecialType.Return, Value1 = returnPoint };
        var skill = new SkillTemplate { Effects = [new SkillEffect { Template = teleport }] };

        await Assert.That(Return.CheckUse(owner, skill, new SkillItem { ItemTemplateId = 42376 })).IsEqualTo(expected);
    }

    [Test]
    [Arguments(100u, 278u, true)] // Another room of the same dungeon
    [Arguments(100u, 290u, true)] // A room listed under the other version of the dungeon
    [Arguments(100u, 183u, false)] // Out of the dungeon
    [Arguments(0u, 278u, false)] // From the open world
    public async Task APortalToAnotherRoomStaysInTheDungeon(uint instance, uint zone, bool expected)
    {
        var world = new WorldInstance(new WorldTemplate { ZoneKeys = [278] }, 0, true, instance);
        var worlds = (ConcurrentDictionary<uint, WorldInstance>)typeof(WorldManager)
            .GetField("_worlds", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(WorldManager.Instance)!;
        worlds[0] = new WorldInstance(new WorldTemplate { ZoneKeys = [183] }, 0, true, 0);
        worlds[instance] = world;
        var owner = new Traveller { ParentWorld = world };

        await Assert.That(Return.IsInSameDungeon(owner, new Destination { ZoneId = zone })).IsEqualTo(expected);
    }

    private static void Use(Character owner, int returnPoint) =>
        new Return().Execute(owner, null, owner, null, null, null, null, DateTime.UtcNow, returnPoint, 0, 0, 0);

    private void Install<T>(T instance) where T : class
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _singletons.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
    }

    private static void SetField(PortalManager portals, string field, object value) =>
        typeof(PortalManager).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(portals, value);

    private sealed class Traveller() : Character(new UnitCustomModelParams())
    {
        // The zone rules of a running world play no part here
        public override void OnZoneChange(uint lastZoneKey, uint newZoneKey)
        {
        }
    }
}
