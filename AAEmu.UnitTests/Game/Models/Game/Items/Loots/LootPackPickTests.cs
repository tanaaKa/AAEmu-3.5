using AAEmu.Game.Models.Game.Items.Loots;

namespace AAEmu.UnitTests.Game.Models.Game.Items.Loots;

public class LootPackPickTests
{
    private static List<Loot> Group(params uint[] rates) => [.. rates.Select((rate, index) => new Loot { ItemId = (uint)index + 1, DropRate = rate })];

    [Test]
    [Arguments(0.0, 1u)]
    [Arguments(0.3, 2u)]
    [Arguments(0.6, 3u)]
    [Arguments(0.999, 4u)]
    public async Task PickByRate_EveryItemHasRateOne_EveryItemCanCome(double roll, uint expected)
    {
        await Assert.That(LootPack.PickByRate(Group(1, 1, 1, 1), roll).ItemId).IsEqualTo(expected);
    }

    [Test]
    [Arguments(0.0, 1u)]
    [Arguments(0.74, 1u)]
    [Arguments(0.76, 2u)]
    public async Task PickByRate_DifferentRates_AreShares(double roll, uint expected)
    {
        await Assert.That(LootPack.PickByRate(Group(600_000, 200_000), roll).ItemId).IsEqualTo(expected);
    }

    [Test]
    public async Task PickByRate_NoRates_EveryItemCanCome()
    {
        await Assert.That(LootPack.PickByRate(Group(0, 0), 0.1).ItemId).IsEqualTo(1u);
        await Assert.That(LootPack.PickByRate(Group(0, 0), 0.9).ItemId).IsEqualTo(2u);
    }
}
