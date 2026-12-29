using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.UnitTests.Game.Models.Game.Crime;

public class MurderTests
{
    private readonly Character _killer = new(null) { Id = 10, ObjId = 100 };
    private readonly Character _victim = new(null) { Id = 20, ObjId = 200, Buffs = Mock.Of<IBuffs>().Object };

    [Test]
    public async Task IsMurder_TheKillerStartedIt_Yes()
    {
        _victim.AssaultedBy.Add(_killer.Id);

        await Assert.That(_victim.IsMurder(_killer)).IsTrue();
    }

    [Test]
    public async Task IsMurder_TheVictimStartedIt_No()
    {
        _killer.AssaultedBy.Add(_victim.Id);

        await Assert.That(_victim.IsMurder(_killer)).IsFalse();
    }

    [Test]
    public async Task IsMurder_TheVictimAttackedSomebodyElse_No()
    {
        var buffs = Mock.Of<IBuffs>();
        buffs.CheckBuff((uint)BuffConstants.Retribution).Returns(true);
        _victim.Buffs = buffs.Object;
        _victim.AssaultedBy.Add(_killer.Id);

        await Assert.That(_victim.IsMurder(_killer)).IsFalse();
    }

    [Test]
    public async Task IsMurder_NoKillerOrOneself_No()
    {
        await Assert.That(_victim.IsMurder(null)).IsFalse();
        await Assert.That(_victim.IsMurder(_victim)).IsFalse();
    }
}
