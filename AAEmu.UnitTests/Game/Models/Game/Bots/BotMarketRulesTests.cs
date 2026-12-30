using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Templates;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotMarketRulesTests
{
    private const int Weapon = 1;
    private const int Furniture = 28;
    private const int Ore = BotMarketRules.Materials + 36;

    [Test]
    [Arguments(1, 24, 36, 136)]
    [Arguments(1, 25, 53, 153)]
    [Arguments(1, 24, 0, 24)]
    [Arguments(2, 7, 3, 7)]
    [Arguments(5, 0, 0, 1005)]
    [Arguments(0, 0, 0, 0)]
    public async Task KindOf_AuctionCategories_TellsMaterialsApart(int a, int b, int c, int expected)
    {
        await Assert.That(BotMarketRules.KindOf(a, b, c)).IsEqualTo(expected);
    }

    [Test]
    public async Task IsStocked_GearSuppliesAndMaterials_AreMadeForSaleAndTheRestIsNot()
    {
        await Assert.That(BotMarketRules.IsStocked(Weapon)).IsTrue();
        await Assert.That(BotMarketRules.IsStocked(Ore)).IsTrue();
        await Assert.That(BotMarketRules.IsStocked(23)).IsTrue();
        await Assert.That(BotMarketRules.IsStocked(Furniture)).IsTrue();
        await Assert.That(BotMarketRules.IsStocked(45)).IsTrue();
        await Assert.That(BotMarketRules.IsStocked(30)).IsFalse();
        await Assert.That(BotMarketRules.IsStocked(0)).IsFalse();
        await Assert.That(BotMarketRules.IsStocked(BotMarketRules.Others + 5)).IsFalse();
    }

    [Test]
    public async Task TargetLots_KindsWithManyThings_GetMoreRoom()
    {
        await Assert.That(BotMarketRules.TargetLots(Weapon, 4)).IsEqualTo(12);
        await Assert.That(BotMarketRules.TargetLots(16, 4)).IsEqualTo(8);
        await Assert.That(BotMarketRules.TargetLots(Furniture, 4)).IsEqualTo(16);
        await Assert.That(BotMarketRules.TargetLots(Ore, 4)).IsEqualTo(4);
        await Assert.That(BotMarketRules.TargetLots(Ore, -1)).IsEqualTo(0);
    }

    [Test]
    [Arguments(100L, 0L, 0L, Ore, 0, 100L)]
    [Arguments(100L, 300L, 0L, Ore, 0, 300L)]
    [Arguments(100L, 300L, 200L, Ore, 0, 200L)]
    [Arguments(100L, 0L, 0L, Weapon, 50, 1250L)]
    [Arguments(0L, 0L, 0L, Weapon, 50, 0L)]
    public async Task Worth_MakingCostAndMerchant_SetTheValue(long fair, long making, long merchant, int kind, int level, long expected)
    {
        await Assert.That(BotMarketRules.Worth(fair, making, merchant, kind, level)).IsEqualTo(expected);
    }

    [Test]
    public async Task MakingCosts_ChainOfRecipes_AddsUpAndLeavesOutWhatCannotBeMade()
    {
        var known = new Dictionary<uint, double> { [1] = 10 };
        BotRecipe[] recipes =
        [
            new(3, 1, 50, [(2, 4)]),
            new(2, 2, 0, [(1, 6)]),
            new(5, 1, 0, [(1, 1), (4, 1)]),
            new(1, 1, 0, [(2, 1)])
        ];

        var costs = BotMarketRules.MakingCosts(known, recipes, _ => 0);

        await Assert.That(costs[1]).IsEqualTo(10);
        await Assert.That(costs[2]).IsEqualTo(30);
        await Assert.That(costs[3]).IsEqualTo(170);
        await Assert.That(costs.ContainsKey(5)).IsFalse();
    }

    [Test]
    public async Task MakingCosts_RecipesInACircle_Ends()
    {
        BotRecipe[] recipes = [new(2, 1, 0, [(1, 1)]), new(3, 2, 0, [(2, 1)]), new(2, 2, 0, [(3, 1)])];

        var costs = BotMarketRules.MakingCosts(new Dictionary<uint, double> { [1] = 100 }, recipes, _ => 8);

        await Assert.That(costs[2]).IsGreaterThanOrEqualTo(8);
        await Assert.That(costs[3]).IsGreaterThanOrEqualTo(8);
    }

    [Test]
    public async Task LotSize_AnyStack_StaysWithinStackAndWorth()
    {
        var random = new Random(3);
        for (var i = 0; i < 500; i++)
        {
            var have = random.Next(1, 1000);
            var worth = random.Next(1, 5000);
            var size = BotMarketRules.LotSize(have, worth, BotMarketRules.MaxLotWorth, random);

            await Assert.That(size >= 1 && size <= have).IsTrue();
            await Assert.That(size * (long)worth <= BotMarketRules.MaxLotWorth).IsTrue();
        }

        await Assert.That(BotMarketRules.LotSize(0, 10, 100, random)).IsEqualTo(0);
        await Assert.That(BotMarketRules.LotSize(1, 1_000_000, 100, random)).IsEqualTo(1);
    }

    [Test]
    public async Task PickMostNeeded_ScarceKind_ComesBeforeCrowdedOne()
    {
        int LotsOf(int kind) => kind == Ore ? 0 : 20;
        for (var seed = 0; seed < 50; seed++)
        {
            await Assert.That(BotMarketRules.PickMostNeeded([(23, false), (Ore, false)], LotsOf, 4, new Random(seed))).IsEqualTo(1);
            await Assert.That(BotMarketRules.PickMostNeeded([(23, true), (Ore, false)], LotsOf, 4, new Random(seed))).IsEqualTo(0);
        }

        await Assert.That(BotMarketRules.PickMostNeeded([], LotsOf, 4, new Random(1))).IsEqualTo(-1);
    }

    [Test]
    public async Task PickGood_SeveralLevels_TakesTheLevelWithTheFewestLots()
    {
        BotGood[] goods = [new(1, Weapon, 100, 30, 1), new(2, Weapon, 100, 30, 1), new(3, Weapon, 100, 44, 1), new(4, Weapon, 100, 44, 1)];
        int LotsOf(uint id) => id switch { 1 => 3, 3 => 1, _ => 0 };
        for (var seed = 0; seed < 20; seed++)
            await Assert.That(BotMarketRules.PickGood(goods, LotsOf, new Random(seed)).ItemId).IsEqualTo(4u);
    }

    [Test]
    public async Task BuyAfter_PlayersLot_IsBoughtSoonerThanThatOfABot()
    {
        var runs = TimeSpan.FromHours(6);
        for (ulong lot = 1; lot < 300; lot++)
        {
            var player = BotMarketRules.BuyAfter(lot, runs, false, false);
            var bot = BotMarketRules.BuyAfter(lot, runs, true, false);

            await Assert.That(player <= TimeSpan.FromMinutes(90)).IsTrue();
            await Assert.That(bot >= runs * 0.25 && bot < runs).IsTrue();
            await Assert.That(BotMarketRules.BuyAfter(lot, runs, false, true)).IsEqualTo(TimeSpan.Zero);
            await Assert.That(BotMarketRules.BuyAfter(lot, runs, true, true) <= runs * 0.5).IsTrue();
        }
    }

    [Test]
    public async Task BotOffers_SeveralLots_CountsThemAndKeepsTheLowestPrice()
    {
        var offers = new BotOffers();
        offers.Add(7, Ore, true, 30);
        offers.Add(7, Ore, false, 20);
        offers.Add(8, Ore, true, 0);

        await Assert.That(offers.OfItem(7)).IsEqualTo(2);
        await Assert.That(offers.OfKind(Ore)).IsEqualTo(3);
        await Assert.That(offers.BotLots).IsEqualTo(2);
        await Assert.That(offers.Total).IsEqualTo(3);
        await Assert.That(offers.Prices[7]).IsEqualTo(20);
        await Assert.That(offers.Prices.ContainsKey(8)).IsFalse();
    }

    [Test]
    [Arguments(true, false, false, true)]
    [Arguments(false, true, false, true)]
    [Arguments(false, false, true, true)]
    [Arguments(false, false, false, false)]
    public async Task IsBox_OnlyWhatIsUsedUp_IsOpened(bool byLoot, bool byEffect, bool asReagent, bool expected)
    {
        var box = new ItemTemplate { Id = 5, BindType = ItemBindType.BindOnPickup, UseSkillAsReagent = asReagent };

        await Assert.That(BotBoxes.IsBox(box, OpenSkill(byLoot, byEffect))).IsEqualTo(expected);
    }

    [Test]
    public async Task IsBox_ThatOthersCanBuy_StaysClosed()
    {
        var box = new ItemTemplate { Id = 5, BindType = ItemBindType.Normal, Sellable = true };

        await Assert.That(BotBoxes.IsBox(box, OpenSkill(true, false))).IsFalse();
        await Assert.That(BotBoxes.IsBox(box, null)).IsFalse();
    }

    [Test]
    public async Task IsWorthOpening_MoneyOrGoods_CountAndBoundGearDoesNot()
    {
        var bound = new ItemTemplate { Id = 1, BindType = ItemBindType.BindOnPickup, Sellable = true, Refund = 50 };
        var goods = new ItemTemplate { Id = 2, BindType = ItemBindType.BindOnEquip, Sellable = true, Refund = 50 };
        var money = new ItemTemplate { Id = (uint)ItemConstants.Coins };

        await Assert.That(BotBoxes.IsWorthOpening([])).IsFalse();
        await Assert.That(BotBoxes.IsWorthOpening([null, bound])).IsFalse();
        await Assert.That(BotBoxes.IsWorthOpening([bound, goods])).IsTrue();
        await Assert.That(BotBoxes.IsWorthOpening([money])).IsTrue();
    }

    private static SkillTemplate OpenSkill(bool usedUpByLoot, bool usedUpByEffect)
    {
        var skill = new SkillTemplate();
        skill.Effects.Add(new SkillEffect
        {
            ConsumeSourceItem = usedUpByEffect,
            ConsumeItemCount = 1,
            Template = new GainLootPackItemEffect { ConsumeSourceItem = usedUpByLoot }
        });
        return skill;
    }
}
