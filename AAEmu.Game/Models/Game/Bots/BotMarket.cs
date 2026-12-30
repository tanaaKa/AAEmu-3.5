using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Auction;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills.Effects;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>Something bots can gather or make and offer at the auction house</summary>
/// <param name="Kind">See <see cref="BotMarketRules.KindOf"/></param>
/// <param name="Worth">What one piece is worth in copper</param>
/// <param name="Level">The level a character needs to use it</param>
/// <param name="MaxStack">Most pieces in one stack</param>
public readonly record struct BotGood(uint ItemId, int Kind, long Worth, int Level, int MaxStack);

/// <summary>A recipe reduced to what it costs and gives</summary>
public readonly record struct BotRecipe(uint Product, int Amount, long Money, IReadOnlyList<(uint ItemId, int Count)> Materials);

/// <summary>
/// The rules by which bots keep the auction house varied, apart from the game so that they can be tested
/// </summary>
public static class BotMarketRules
{
    /// <summary>Added to the third auction category of materials, the first two only tell raw from worked ones</summary>
    public const int Materials = 100;

    /// <summary>Added to the first auction category of things without a second one</summary>
    public const int Others = 1000;

    // Second auction categories
    private const int LastGear = 14;
    private const int Potion = 15;
    private const int Drink = 17;
    private const int Tool = 18;
    private const int Alchemy = 22;
    private const int Archeum = 23;
    private const int RawMaterial = 24;
    private const int WorkedMaterial = 25;
    private const int AnimalPen = 26;
    private const int Seed = 27;
    private const int Furniture = 28;
    private const int SheetMusic = 29;
    private const int FirstGem = 40;
    private const int LastGem = 49;

    /// <summary>A lot of materials is worth no more than this many copper, so that others can afford it</summary>
    public const long MaxLotWorth = 30_000;

    /// <summary>A stack worth less than this many copper only takes room away from better goods</summary>
    public const long MinLotWorth = 100;

    /// <summary>The most one piece may be worth for bots to make it for sale</summary>
    private const long MaxGearWorth = 350_000;
    private const long MaxSupplyWorth = 6_000;
    private const long MaxMaterialWorth = 12_000;
    private const long MaxCraftWorth = 100_000;

    /// <summary>Gear is worth at least this many copper for each level it asks for</summary>
    private const int GearWorthPerLevel = 25;

    /// <summary>The third categories of raw and worked materials that crafters buy</summary>
    private static readonly HashSet<int> s_craftMaterials = [36, 37, 38, 39, 40, 42, 43, 44, 45, 46, 47, 48, 49, 51, 52, 53, 54, 55, 56, 57, 61, 70];

    private static readonly int[] s_lotSizes = [100, 50, 30, 20, 10, 5];

    /// <summary>
    /// The kind of goods an item belongs to, by its auction categories
    /// </summary>
    /// <returns>0 for things without a category</returns>
    public static int KindOf(int categoryA, int categoryB, int categoryC)
    {
        if (categoryB is RawMaterial or WorkedMaterial && categoryC > 0)
            return Materials + categoryC;
        if (categoryB > 0)
            return categoryB;
        return categoryA > 0 ? Others + categoryA : 0;
    }

    /// <summary>Weapons, armor, jewelry and instruments</summary>
    public static bool IsGear(int kind) => kind is > 0 and <= LastGear;

    /// <summary>Potions, food, drinks, grimoires and archeum</summary>
    private static bool IsSupply(int kind) => kind is >= Potion and <= Drink or Alchemy or Archeum;

    /// <summary>What other crafters make, which is tools, animal pens, seed bundles, furniture, sheet music and gems for gear</summary>
    private static bool IsCraft(int kind) => kind is Tool or AnimalPen or Seed or Furniture or SheetMusic or >= FirstGem and <= LastGem;

    /// <summary>Whether bots gather or make goods of a kind to sell them</summary>
    public static bool IsStocked(int kind) => IsGear(kind) || IsSupply(kind) || IsCraft(kind) || s_craftMaterials.Contains(kind - Materials);

    /// <summary>The most one piece of a kind may be worth for bots to make it for sale</summary>
    public static long MaxStockWorth(int kind) => IsGear(kind) ? MaxGearWorth : IsSupply(kind) ? MaxSupplyWorth : IsCraft(kind) ? MaxCraftWorth : MaxMaterialWorth;

    /// <summary>How many lots of a kind bots try to have on offer. Kinds with many different things in them get more room.</summary>
    public static int TargetLots(int kind, int lotsPerKind)
    {
        var share = kind switch
        {
            Furniture => 4,
            >= Potion and <= Drink or Tool or Seed => 2,
            _ => IsGear(kind) ? 3 : 1
        };
        return Math.Max(0, lotsPerKind) * share;
    }

    /// <summary>
    /// The goods of one kind that are needed most. The level with the fewest lots comes first, then what nobody offers yet.
    /// </summary>
    /// <param name="goods">At least one, all of the same kind</param>
    /// <param name="lotsOfItem">How many lots of an item are on offer</param>
    public static BotGood PickGood(IEnumerable<BotGood> goods, Func<uint, int> lotsOfItem, Random random)
    {
        return goods.GroupBy(good => good.Level).Select(level => level.ToList())
            .OrderBy(level => level.Sum(good => lotsOfItem(good.ItemId))).ThenBy(_ => random.Next()).First()
            .OrderBy(good => lotsOfItem(good.ItemId)).ThenBy(_ => random.Next()).First();
    }

    /// <summary>
    /// What one piece of an item is worth
    /// </summary>
    /// <param name="fair">The value that follows from what merchants pay for it</param>
    /// <param name="makingCost">What it takes to make one, 0 when nobody can</param>
    /// <param name="merchantPrice">What it costs at a merchant, 0 when none sells it</param>
    public static long Worth(long fair, long makingCost, long merchantPrice, int kind, int level)
    {
        var worth = Math.Max(fair, makingCost);
        if (worth > 0 && IsGear(kind))
            worth = Math.Max(worth, Math.Max(0, level) * GearWorthPerLevel);
        return merchantPrice > 0 ? Math.Min(worth, merchantPrice) : worth;
    }

    /// <summary>
    /// What it costs to make things from what can be gathered and bought
    /// </summary>
    /// <param name="known">The worth of everything that is not made, by item</param>
    /// <param name="recipes">All recipes</param>
    /// <param name="fairValue">The value that follows from what merchants pay, a product is worth no less</param>
    /// <returns>The known values and those of all products that can be made from them</returns>
    public static Dictionary<uint, double> MakingCosts(IReadOnlyDictionary<uint, double> known, IReadOnlyList<BotRecipe> recipes, Func<uint, long> fairValue)
    {
        var costs = new Dictionary<uint, double>(known);
        // A product can be the material of the next recipe, the longest chain of the game has about ten steps
        for (var pass = 0; pass < 25; pass++)
        {
            var isChanged = false;
            foreach (var recipe in recipes)
            {
                if (recipe.Amount <= 0 || recipe.Materials.Count == 0 || known.ContainsKey(recipe.Product))
                    continue;

                double cost = Math.Max(0, recipe.Money);
                var canMake = true;
                foreach (var (itemId, count) in recipe.Materials)
                {
                    if (!costs.TryGetValue(itemId, out var unit))
                    {
                        canMake = false;
                        break;
                    }

                    cost += unit * count;
                }

                if (!canMake)
                    continue;

                cost = Math.Max(cost / recipe.Amount, fairValue(recipe.Product));
                if (costs.TryGetValue(recipe.Product, out var before) && cost >= before - 0.01)
                    continue;

                costs[recipe.Product] = cost;
                isChanged = true;
            }

            if (!isChanged)
                break;
        }

        return costs;
    }

    /// <summary>
    /// How many pieces go into one lot. A big stack is worth more than most can pay, so it goes up in parts.
    /// </summary>
    /// <param name="have">How many pieces there are</param>
    /// <param name="worth">What one piece is worth</param>
    /// <param name="maxLotWorth">What the whole lot may be worth</param>
    public static int LotSize(int have, long worth, long maxLotWorth, Random random)
    {
        if (have <= 1)
            return Math.Max(0, have);

        var most = (int)Math.Clamp(maxLotWorth / Math.Max(1, worth), 1, have);
        var sizes = s_lotSizes.Where(size => size <= most).ToList();
        if (sizes.Count == 0)
            return most;

        // One of the three biggest that fit, so that small orders are served as well
        var size = sizes[random.Next(Math.Min(3, sizes.Count))];
        // Nobody keeps a handful back
        return have <= most && have - size < 5 ? have : size;
    }

    /// <summary>
    /// The candidate that is needed most at the auction house. What the bot made to sell comes first, then the kind with
    /// the fewest lots for its size. Chance decides between equals.
    /// </summary>
    /// <param name="candidates">The kind of every candidate and whether the bot made it to sell</param>
    /// <param name="lotsOfKind">How many lots of a kind are on offer</param>
    /// <returns>Its index, -1 without candidates</returns>
    public static int PickMostNeeded(IReadOnlyList<(int Kind, bool IsMade)> candidates, Func<int, int> lotsOfKind, int lotsPerKind, Random random)
    {
        var best = -1;
        var bestScore = double.MaxValue;
        for (var i = 0; i < candidates.Count; i++)
        {
            var (kind, isMade) = candidates[i];
            var score = lotsOfKind(kind) / (double)Math.Max(1, TargetLots(kind, lotsPerKind)) + random.NextDouble() * 0.2 - (isMade ? 1_000 : 0);
            if (score >= bestScore)
                continue;

            best = i;
            bestScore = score;
        }

        return best;
    }

    /// <summary>
    /// How long a lot is up before bots buy it. Without a wait hundreds of bots empty the auction house before a player has seen it.
    /// </summary>
    /// <param name="lotId">Decides within the limits, so that every bot comes to the same answer</param>
    /// <param name="runs">How long the lot is on offer in all</param>
    /// <param name="fromBot">Whether a bot sells it</param>
    /// <param name="isNeeded">Whether the buyer has a use for it</param>
    public static TimeSpan BuyAfter(ulong lotId, TimeSpan runs, bool fromBot, bool isNeeded)
    {
        var share = lotId * 2654435761UL % 1000 / 1000d;
        if (!fromBot)
            return isNeeded ? TimeSpan.Zero : TimeSpan.FromMinutes(5 + share * 85);

        if (!isNeeded)
            return runs * (0.25 + share * 0.6);

        var wait = TimeSpan.FromMinutes(30 + share * 210);
        return wait < runs * 0.5 ? wait : runs * 0.5;
    }
}

/// <summary>What is on offer at the auction house at one moment</summary>
public sealed class BotOffers
{
    private readonly Dictionary<uint, int> _byItem = [];
    private readonly Dictionary<int, int> _byKind = [];

    /// <summary>The lowest buyout for one piece of each item</summary>
    public Dictionary<uint, long> Prices { get; } = [];

    /// <summary>How many lots bots have up for sale</summary>
    public int BotLots { get; private set; }

    public int Total { get; private set; }

    public int KindCount => _byKind.Count;

    public int OfItem(uint itemId) => _byItem.GetValueOrDefault(itemId);

    public int OfKind(int kind) => _byKind.GetValueOrDefault(kind);

    public void Add(uint itemId, int kind, bool fromBot, long unitPrice)
    {
        _byItem[itemId] = OfItem(itemId) + 1;
        _byKind[kind] = OfKind(kind) + 1;
        Total++;
        if (fromBot)
            BotLots++;
        if (unitPrice > 0 && (!Prices.TryGetValue(itemId, out var known) || unitPrice < known))
            Prices[itemId] = unitPrice;
    }
}

/// <summary>
/// What bots know about goods. It tells what things are worth, what can be gathered or made for sale and what is on offer.
/// </summary>
public static class BotMarket
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Finds far too rare for the little a merchant pays, a Thunderstruck Tree, an Earthmana Leaf, Pure Archeum Ore and an Archeum Log
    /// </summary>
    private static readonly HashSet<uint> s_rare = [15709, 32038, 17715, 18442];

    private sealed record Knowledge(Dictionary<uint, long> MakingCosts, HashSet<uint> AtMerchants, List<BotGood> Goods);

    private static readonly Lock s_lock = new();
    private static volatile Knowledge s_knowledge;
    private static volatile BotOffers s_offers = new();
    private static long s_offersAt;

    /// <summary>For the bot list</summary>
    public static string Diagnostics
    {
        get
        {
            var offers = Count();
            return $"{offers.Total} lots of {offers.KindCount} kinds on offer, {offers.BotLots} from bots, {s_knowledge?.Goods.Count ?? 0} goods bots can make for sale";
        }
    }

    /// <summary>What bots can gather or make for sale</summary>
    public static IReadOnlyList<BotGood> Goods => Know().Goods;

    public static int KindOf(ItemTemplate template) => BotMarketRules.KindOf(template.AuctionCategoryA, template.AuctionCategoryB, template.AuctionCategoryC);

    /// <summary>What one piece of an item is worth to a bot, in copper</summary>
    public static long Worth(ItemTemplate template)
    {
        var knowledge = Know();
        return BotMarketRules.Worth(BotTrader.FairValue(template.Refund, template.Price), knowledge.MakingCosts.GetValueOrDefault(template.Id),
            knowledge.AtMerchants.Contains(template.Id) ? template.Price : 0, KindOf(template), template.LevelRequirement);
    }

    /// <summary>Counts what is on offer right now</summary>
    public static BotOffers Count()
    {
        var offers = new BotOffers();
        foreach (var lot in AuctionManager.Instance.AuctionLots.Values)
        {
            if (lot.Item?.Template is { } template)
                offers.Add(template.Id, KindOf(template), IsFromBot(lot), lot.DirectMoney > 0 ? Math.Max(1L, lot.DirectMoney / Math.Max(1, lot.Item.Count)) : 0);
        }

        return offers;
    }

    /// <summary>What was on offer within the last minute</summary>
    public static BotOffers Offers()
    {
        var ticks = DateTime.UtcNow.Ticks;
        var last = Interlocked.Read(ref s_offersAt);
        if (ticks - last >= TimeSpan.TicksPerMinute && Interlocked.CompareExchange(ref s_offersAt, ticks, last) == last)
            s_offers = Count();
        return s_offers;
    }

    public static bool IsFromBot(AuctionLot lot) => BotManager.IsBotAccount(NameManager.Instance.GetCharacterAccount(lot.ClientId));

    /// <summary>Whether bots buy a lot already, see <see cref="BotMarketRules.BuyAfter"/></summary>
    public static bool IsUpForBots(AuctionLot lot, bool isNeeded, DateTime now) =>
        now >= lot.PostDate + BotMarketRules.BuyAfter(lot.Id, lot.EndTime - lot.PostDate, IsFromBot(lot), isNeeded);

    private static Knowledge Know()
    {
        if (s_knowledge is { } known)
            return known;

        lock (s_lock)
            return s_knowledge ??= Learn();
    }

    private static Knowledge Learn()
    {
        try
        {
            var templates = new Dictionary<uint, ItemTemplate>();
            foreach (var template in ItemManager.Instance.GetAllItems())
                templates[template.Id] = template;

            var recipes = new List<BotRecipe>();
            foreach (var craft in CraftManager.Instance.GetCrafts())
            {
                var materials = craft.CraftMaterials.ConvertAll(material => (material.ItemId, material.Amount));
                foreach (var product in craft.CraftProducts)
                    recipes.Add(new BotRecipe(product.ItemId, product.Amount, craft.MoneyCost, materials));
            }

            return Learn(templates, WithSealedGear(templates, recipes), DoodadManager.Instance.GetLootItemIds(), SoldByMerchants(),
                id => LocalizationManager.Instance.Get("items", "name", id));
        }
        catch (Exception e)
        {
            Logger.Error(e, "Bots do not know what goods are worth");
            return new Knowledge([], [], []);
        }
    }

    /// <summary>
    /// Crafters of 3.5 make most gear sealed, and opening it gives one of a few pieces. Those are worth what the sealed one costs,
    /// so opening takes the place of any other recipe for them.
    /// </summary>
    private static List<BotRecipe> WithSealedGear(Dictionary<uint, ItemTemplate> templates, List<BotRecipe> recipes)
    {
        var opened = new List<BotRecipe>();
        foreach (var id in recipes.Select(recipe => recipe.Product).Distinct())
        {
            if (!templates.TryGetValue(id, out var box) || box.UseSkillId == 0)
                continue;

            var contents = (SkillManager.Instance.GetSkillTemplate(box.UseSkillId)?.Effects ?? []).Select(effect => effect.Template).OfType<GainLootPackItemEffect>()
                .SelectMany(effect => LootGameData.Instance.GetPack(effect.LootPackId)?.Loots ?? []).Select(loot => loot.ItemId).Distinct().ToList();
            if (contents.Count > 0 && contents.All(item => templates.TryGetValue(item, out var template) && BotMarketRules.IsGear(KindOf(template))))
                opened.AddRange(contents.Select(item => new BotRecipe(item, 1, 0, [(id, 1)])));
        }

        var unsealed = opened.Select(recipe => recipe.Product).ToHashSet();
        return [.. recipes.Where(recipe => !unsealed.Contains(recipe.Product)), .. opened];
    }

    private static Knowledge Learn(Dictionary<uint, ItemTemplate> templates, List<BotRecipe> recipes, HashSet<uint> gathered, HashSet<uint> atMerchants,
        Func<uint, string> nameOf)
    {
        long Fair(uint id) => templates.TryGetValue(id, out var template) ? BotTrader.FairValue(template.Refund, template.Price) : 0;
        bool IsFree(uint id) => templates.TryGetValue(id, out var template) && template.BindType is not (ItemBindType.BindOnPickup or ItemBindType.BindOnPickupPack);

        var products = recipes.Select(recipe => recipe.Product).ToHashSet();
        var materials = recipes.SelectMany(recipe => recipe.Materials).Select(material => material.ItemId).ToHashSet();
        var known = new Dictionary<uint, double>();
        foreach (var id in atMerchants)
        {
            if (IsFree(id) && templates[id].Price > 0)
                known[id] = templates[id].Price;
        }

        foreach (var id in gathered)
        {
            if (IsFree(id) && Fair(id) > 0 && !products.Contains(id))
                known.TryAdd(id, Fair(id));
        }

        var usable = recipes.Where(recipe => IsFree(recipe.Product)).ToList();
        var costs = BotMarketRules.MakingCosts(known, usable, Fair);

        // What grows wild although its recipe is out of reach is a start for more recipes
        foreach (var id in gathered)
        {
            if (IsFree(id) && Fair(id) > 0 && !costs.ContainsKey(id))
                known[id] = Fair(id);
        }

        costs = BotMarketRules.MakingCosts(known, usable, Fair);

        // Some materials of ordinary gear come from nowhere bots know of. What a merchant pays tells their worth, but only gear is made from them.
        foreach (var id in materials)
        {
            if (!costs.ContainsKey(id) && IsFree(id) && templates[id].Refund > 1 && !BotMarketRules.IsGear(KindOf(templates[id])))
                known.TryAdd(id, Fair(id));
        }

        foreach (var (id, cost) in BotMarketRules.MakingCosts(known, usable, Fair))
        {
            if (BotMarketRules.IsGear(KindOf(templates[id])) && templates[id].BindType == ItemBindType.Normal)
                costs.TryAdd(id, cost);
        }

        var made = costs.Where(entry => products.Contains(entry.Key)).ToDictionary(entry => entry.Key, entry => (long)Math.Ceiling(entry.Value));

        var goods = new List<BotGood>();
        foreach (var (id, cost) in costs)
        {
            var template = templates[id];
            var kind = KindOf(template);
            if (!BotMarketRules.IsStocked(kind) || atMerchants.Contains(id) || s_rare.Contains(id) || template.Refund <= 1
                || !BotTrader.CanSell(template, false, false) || string.IsNullOrWhiteSpace(nameOf(id)))
                continue;

            // Materials are what recipes ask for, everything else has to come out of one
            if (kind > BotMarketRules.Materials ? !materials.Contains(id) || template.MaxCount < 2 : !products.Contains(id))
                continue;
            if (BotMarketRules.IsGear(kind) && template.LevelRequirement < 1)
                continue;

            var worth = BotMarketRules.Worth(Fair(id), (long)Math.Ceiling(cost), 0, kind, template.LevelRequirement);
            if (worth > 0 && worth <= BotMarketRules.MaxStockWorth(kind))
                goods.Add(new BotGood(id, kind, worth, template.LevelRequirement, Math.Max(1, template.MaxCount)));
        }

        Logger.Info($"Bot market: {made.Count} products can be made, {goods.Count} goods of {goods.Select(good => good.Kind).Distinct().Count()} kinds are for sale");
        return new Knowledge(made, atMerchants, goods);
    }

    /// <summary>
    /// What merchants who stand in the world sell for money. The game data lists many more who are nowhere.
    /// </summary>
    private static HashSet<uint> SoldByMerchants()
    {
        var result = new HashSet<uint>();
        var spawners = WorldManager.Instance.GetWorld(WorldManager.DefaultInstanceId)?.SpawnManager?.GetAllSpawners();
        if (spawners == null)
            return result;

        foreach (var npcId in spawners.Values.SelectMany(list => list).Select(spawner => spawner.UnitId).Distinct())
        {
            foreach (var entry in NpcManager.Instance.GetGoods(npcId)?.Items ?? [])
            {
                if (entry.KindId == 0)
                    result.Add(entry.ItemId);
            }
        }

        return result;
    }
}
