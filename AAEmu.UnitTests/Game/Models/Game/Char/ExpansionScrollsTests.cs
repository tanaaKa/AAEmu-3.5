using AAEmu.Game.Models.Game.Char;

namespace AAEmu.UnitTests.Game.Models.Game.Char;

public class ExpansionScrollsTests
{
    [Test]
    [Arguments(ExpansionScrolls.Dropped, ExpansionScrolls.Accepted, ExpansionScrolls.Accepted)]
    [Arguments(ExpansionScrolls.Dropped, ExpansionScrolls.Dropped, ExpansionScrolls.Dropped)]
    [Arguments(ExpansionScrolls.Dropped, 0u, ExpansionScrolls.Dropped)]
    [Arguments(500u, ExpansionScrolls.Accepted, 500u)]
    public async Task Replace_OnlyTheScrollNoWindowAsksFor(uint itemId, uint asked, uint expected)
    {
        await Assert.That(ExpansionScrolls.Replace(itemId, id => id == asked)).IsEqualTo(expected);
    }
}
