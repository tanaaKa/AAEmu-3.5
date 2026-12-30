using System.Reflection;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills.Buffs;

namespace AAEmu.UnitTests.Game.Core.Managers;

public class ManaRegenManagerTests
{
    [Test]
    public void Initialize_SubscribesToTickManager()
    {
        var mockTick = Mock.Of<ITickManager>();
        var handler = new TickManager.TickEventHandler();
        mockTick.OnTick.Returns(handler);

        var manager = new ManaRegenManager(mockTick.Object);
        manager.Initialize();

        mockTick.OnTick.WasCalled(Times.Once);
    }

    [Test]
    public async Task Register_CharacterOfANewLogin_TakesThePlaceOfTheOldOne()
    {
        var manager = new ManaRegenManager(null);
        var registrations = new Dictionary<uint, ManaRegenTemplate>();
        typeof(ManaRegenManager).GetProperty("Registrations", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(manager, registrations);
        var before = new ManaRegenTemplate(new Character(null) { Id = 5 }, 200, 0.5, 10);
        var after = new ManaRegenTemplate(new Character(null) { Id = 5 }, 200, 0.5, 10);

        manager.Register(before.Owner, before);
        manager.Register(before.Owner, new ManaRegenTemplate(before.Owner, 200, 0.5, 10));
        await Assert.That(registrations[5]).IsSameReferenceAs(before);

        manager.Register(after.Owner, after);
        await Assert.That(registrations[5]).IsSameReferenceAs(after);
    }
}
