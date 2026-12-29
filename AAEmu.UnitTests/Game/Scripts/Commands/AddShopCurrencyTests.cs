using AAEmu.Game.Scripts.Commands;

namespace AAEmu.UnitTests.Game.Scripts.Commands;

public class AddShopCurrencyTests
{
    [Test]
    [Arguments(100, 50, 50)]
    [Arguments(100, -30, -30)]
    [Arguments(100, -500, -100)]
    [Arguments(100, int.MaxValue, int.MaxValue - 100)]
    [Arguments(0, int.MinValue, 0)]
    public async Task LimitChange_AnyAmount_KeepsBalanceValid(int balance, int amount, int expected)
    {
        await Assert.That(AddShopCurrency.LimitChange(balance, amount)).IsEqualTo(expected);
    }
}
