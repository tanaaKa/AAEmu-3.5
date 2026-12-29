using AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

namespace AAEmu.UnitTests.Game.Models.Game.Skills.Effects.SpecialEffects;

public class GiveCashPointTests
{
    [Test]
    [Arguments(0, 1000, 1000)] // 1000 Credits
    [Arguments(1250, 0, 1250)] // APEX
    [Arguments(0, 0, 0)] // Mana skill of some drinks
    public async Task GetAmount_ValuesOfTheGame_FindsAmount(int value1, int value2, int expected)
    {
        await Assert.That(GiveCashPoint.GetAmount(value1, value2)).IsEqualTo(expected);
    }
}
