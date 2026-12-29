using AAEmu.Game.Core.Network.Connections;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

public class CharacterMoneyTests
{
    [Test]
    [Arguments(500L, 500, true, 0L)]
    [Arguments(500L, 501, false, 500L)]
    [Arguments(0L, 1, false, 0L)]
    public async Task SubtractMoney_NotEnough_IsRefusedAndTakesNothing(long money, int price, bool paid, long left)
    {
        var purse = NewCharacter();
        purse.Money = money;
        var bank = NewCharacter();
        bank.Money2 = money;

        await Assert.That(purse.SubtractMoney(SlotType.Inventory, price)).IsEqualTo(paid);
        await Assert.That(purse.Money).IsEqualTo(left);
        await Assert.That(bank.SubtractMoney(SlotType.Bank, price)).IsEqualTo(paid);
        await Assert.That(bank.Money2).IsEqualTo(left);
    }

    private static Character NewCharacter()
    {
        return new Character(null) { Connection = new GameConnection(new BotSession { SkipEncoding = true }) };
    }
}
