using System.Collections.Concurrent;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What an item does for the one who uses it</summary>
public enum BotConsumableKind
{
    None,

    /// <summary>Gives health at once</summary>
    HealthPotion,

    /// <summary>Gives mana at once</summary>
    ManaPotion,

    /// <summary>Gives health over time</summary>
    Food,

    /// <summary>Gives mana over time</summary>
    Drink
}

/// <summary>
/// Potions in a fight, food and drink after it, and a small stock of them bought from merchants.
/// What an item is good for is read from the effects of the skill it casts, so no item ids are written down here.
/// </summary>
public class BotConsumables(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    private static readonly TimeSpan s_interval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_backoff = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_shopInterval = TimeSpan.FromSeconds(30);
    private static readonly ConcurrentDictionary<uint, (BotConsumableKind Kind, uint BuffId)> s_kinds = new();

    private static int s_potions;
    private static int s_meals;
    private static int s_bought;
    private static int s_cooked;
    private static int s_refused;

    private DateTime _nextCheck;
    private DateTime _nextShop;
    private DateTime _shopDeadline;
    private bool _shopping;
    private bool _busy;
    private bool _isEating;
    private readonly DateTime[] _retryAt = new DateTime[5];

    /// <summary>For /bot info</summary>
    public static string Diagnostics =>
        $"{s_potions} potions used, {s_meals} times eaten or drunk, {s_bought} bought, {s_cooked} meals bought on the way, {s_refused} uses refused, {s_kinds.Count} kinds of item looked at";

    #region Rules

    /// <summary>A potion is for a fight that goes badly</summary>
    public static bool WantsPotion(bool enabled, bool fighting, int percent, int belowPercent)
    {
        return enabled && fighting && percent < belowPercent;
    }

    /// <summary>Food and drink are for after the fight, and only while the last helping is not still working</summary>
    public static bool WantsMeal(bool enabled, bool fighting, int percent, int belowPercent, bool alreadyWorking)
    {
        return enabled && !fighting && !alreadyWorking && percent < belowPercent;
    }

    /// <summary>How many of an item to buy to get back to the wanted stock without spending more than a share of the purse</summary>
    public static int BuyCount(int have, int wanted, long money, int price, int maxSharePercent)
    {
        if (have >= wanted || price <= 0 || money <= 0)
            return 0;

        var affordable = money * Math.Clamp(maxSharePercent, 0, 100) / 100 / price;
        return (int)Math.Min(wanted - have, affordable);
    }

    /// <summary>
    /// The level of character an item is made for. Food of 3.5 asks for no level, the level of the item tells how much it restores.
    /// </summary>
    public static int StrengthOf(int itemLevel, int levelRequirement) => Math.Max(itemLevel, levelRequirement);

    /// <summary>
    /// Picks the strongest item a character is far enough for, the weakest when all are above it
    /// </summary>
    /// <returns>Its index, -1 without items</returns>
    public static int PickStrength(IReadOnlyList<int> strengths, int level)
    {
        var best = -1;
        for (var i = 0; i < strengths.Count; i++)
        {
            if (best < 0)
            {
                best = i;
                continue;
            }

            var fits = strengths[i] <= level;
            var bestFits = strengths[best] <= level;
            if (fits != bestFits ? fits : fits ? strengths[i] > strengths[best] : strengths[i] < strengths[best])
                best = i;
        }

        return best;
    }

    /// <summary>What a skill does for its user, going by its effects</summary>
    public static BotConsumableKind KindOf(bool healsNow, bool manaNow, bool healsOverTime, bool manaOverTime)
    {
        if (healsNow)
            return BotConsumableKind.HealthPotion;
        if (manaNow)
            return BotConsumableKind.ManaPotion;
        if (healsOverTime)
            return BotConsumableKind.Food;
        return manaOverTime ? BotConsumableKind.Drink : BotConsumableKind.None;
    }

    #endregion

    /// <summary>The category of the skills that items have</summary>
    private const int ItemSkillCategory = 5;

    /// <summary>What an item is good for, and the buff it leaves when it works over time</summary>
    public static (BotConsumableKind Kind, uint BuffId) Classify(ItemTemplate template)
    {
        // Some weapons and shields restore health as well, but nobody eats them
        if (template == null || template.UseSkillId == 0 || template is EquipItemTemplate)
            return (BotConsumableKind.None, 0);

        return s_kinds.GetOrAdd(template.Id, _ =>
        {
            try
            {
                var skill = SkillManager.Instance.GetSkillTemplate(template.UseSkillId);
                if (skill?.Effects == null || skill.CategoryId != ItemSkillCategory)
                    return (BotConsumableKind.None, 0u);

                bool healsNow = false, manaNow = false, healsOverTime = false, manaOverTime = false;
                var buffId = 0u;
                foreach (var effect in skill.Effects)
                {
                    // Dishes of all levels share one skill that has an effect for each of them
                    if (skill.HasEffectsByItemLevel && effect != null && (template.Level < effect.StartLevel || template.Level > effect.EndLevel))
                        continue;

                    switch (effect?.Template)
                    {
                        case HealEffect:
                            healsNow = true;
                            break;
                        case RestoreManaEffect:
                            manaNow = true;
                            break;
                        case BuffEffect { Buff: { Kind: BuffKind.Good } buff }:
                            foreach (var tick in buff.TickEffects)
                            {
                                foreach (var ticked in TickedEffects(SkillManager.Instance.GetEffectTemplate(tick.EffectId)))
                                {
                                    healsOverTime |= ticked is HealEffect;
                                    manaOverTime |= ticked is RestoreManaEffect;
                                }
                            }

                            if (healsOverTime || manaOverTime)
                                buffId = buff.Id;
                            break;
                    }
                }

                return (KindOf(healsNow, manaNow, healsOverTime, manaOverTime), buffId);
            }
            catch (Exception)
            {
                return (BotConsumableKind.None, 0u);
            }
        });
    }

    /// <summary>What happens on a tick, which can be a skill of its own as with the food of 3.5</summary>
    private static IEnumerable<EffectTemplate> TickedEffects(EffectTemplate ticked)
    {
        if (ticked is SpecialEffect { SpecialEffectTypeId: SpecialType.SkillUse, Value1: > 0 } use
            && SkillManager.Instance.GetSkillTemplate((uint)use.Value1) is { } skill)
            return skill.Effects.Select(effect => effect?.Template);

        return [ticked];
    }

    private static int StrengthOf(ItemTemplate template) => StrengthOf(template.Level, template.LevelRequirement);

    /// <summary>True for an item a bot keeps to use, so it is not sold or thrown out</summary>
    public static bool IsConsumable(ItemTemplate template)
    {
        return Classify(template).Kind != BotConsumableKind.None;
    }

    /// <summary>
    /// Uses what the bot needs right now and keeps its stock up
    /// </summary>
    /// <param name="character">The bot's character</param>
    /// <param name="now">The time</param>
    /// <param name="fighting">The bot has an enemy</param>
    /// <returns>True when the bot is busy eating or walking to a merchant and should do nothing else</returns>
    public bool Update(Character character, DateTime now, bool fighting)
    {
        if (!Config.Consumables)
            return false;
        if (now < _nextCheck)
            return _busy && !fighting;
        _nextCheck = now + s_interval;
        _busy = false;

        try
        {
            var health = character.Hpp;
            var mana = BotBrain.ManaPercent(character);

            if (WantsPotion(true, fighting, health, Config.PotionBelowPercent) && Use(character, now, BotConsumableKind.HealthPotion))
                return false;
            if (WantsPotion(true, fighting, mana, Config.ManaPotionBelowPercent) && Use(character, now, BotConsumableKind.ManaPotion))
                return false;
            if (fighting || character.IsInBattle)
                return false;

            // A new bite would break off the one before
            if (character.SkillTask != null)
                return _busy = _isEating;
            _isEating = false;

            if (WantsMeal(true, false, health, Config.FoodBelowPercent, false) && Eat(character, now, BotConsumableKind.Food))
                return true;
            if (WantsMeal(true, false, mana, Config.FoodBelowPercent, false) && Eat(character, now, BotConsumableKind.Drink))
                return true;

            _busy = Config.BuyConsumables && Shop(character, now);
            return _busy;
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name}: consumables failed");
            return false;
        }
    }

    /// <summary>
    /// Eats or drinks, and gets something first when there is nothing left
    /// </summary>
    private bool Eat(Character character, DateTime now, BotConsumableKind kind)
    {
        if (now < _retryAt[(int)kind])
            return false;
        if (Use(character, now, kind))
            return true;
        if (!Config.GiveMeals || Stock(character, kind) > 0)
            return false;
        if (BuyMeal(character, kind))
            return Use(character, now, kind);

        _retryAt[(int)kind] = now + s_backoff;
        return false;
    }

    /// <summary>
    /// Pays for a few dishes on the spot. In 3.5 cooks make them and no merchant sells any.
    /// </summary>
    private static bool BuyMeal(Character character, BotConsumableKind kind)
    {
        var bag = character.Inventory.Bag;
        if (bag.FreeSlotCount < 2)
            return false;

        var dishes = BotMarket.Goods.Where(good => ItemManager.Instance.GetTemplate(good.ItemId) is { } template
                                                   && template.LevelRequirement <= character.Level && Classify(template).Kind == kind).ToList();
        var index = PickStrength(dishes.ConvertAll(good => StrengthOf(ItemManager.Instance.GetTemplate(good.ItemId))), character.Level);
        if (index < 0)
            return false;

        var price = (int)dishes[index].Worth;
        var count = BuyCount(0, Math.Min(Config.MealsPerPurchase, dishes[index].MaxStack), character.Money, price, Config.ConsumableMoneyPercent);
        if (count <= 0 || !bag.AcquireDefaultItem(ItemTaskType.StoreBuy, dishes[index].ItemId, count))
            return false;

        character.SubtractMoney(SlotType.Inventory, price * count, ItemTaskType.StoreBuy);
        Interlocked.Add(ref s_cooked, count);
        return true;
    }

    private bool Use(Character character, DateTime now, BotConsumableKind kind)
    {
        if (now < _retryAt[(int)kind])
            return false;

        var usable = character.Inventory.Bag.Items
            .Where(item => item?.Template != null && item.Template.LevelRequirement <= character.Level && Classify(item.Template).Kind == kind).ToList();
        var index = PickStrength(usable.ConvertAll(item => StrengthOf(item.Template)), character.Level);
        if (index < 0)
            return false;

        var best = usable[index];
        var bestBuff = Classify(best.Template).BuffId;
        if (bestBuff != 0 && character.Buffs.CheckBuff(bestBuff))
            return false;

        var skillTemplate = SkillManager.Instance.GetSkillTemplate(best.Template.UseSkillId);
        if (skillTemplate == null || (skillTemplate.CooldownTime > 0 && character.Cooldowns.CheckCooldown(skillTemplate.Id)))
            return false;

        var caster = new SkillItem { ObjId = character.ObjId, ItemId = best.Id };
        var result = new Skill(skillTemplate, character).Use(character, caster, new SkillCastUnitTarget(character.ObjId),
            SkillObject.GetByType(SkillObjectType.None), true, out _);
        if (result != SkillResult.Success)
        {
            _retryAt[(int)kind] = now + s_backoff;
            if (Interlocked.Increment(ref s_refused) <= 10)
                Logger.Info($"Bot {bot.Name} could not use item {best.TemplateId} ({kind}): {result}");
            return false;
        }

        if (kind is BotConsumableKind.Food or BotConsumableKind.Drink)
        {
            // A meal is eaten standing still
            bot.Mover.PauseUntil(now + TimeSpan.FromSeconds(Math.Max(1, Config.MealSeconds)));
            Interlocked.Increment(ref s_meals);
            _isEating = true;
        }
        else
        {
            Interlocked.Increment(ref s_potions);
        }

        return true;
    }

    private static int Stock(Character character, BotConsumableKind kind)
    {
        var count = 0;
        foreach (var item in character.Inventory.Bag.Items.ToList())
        {
            if (item.Template != null && item.Template.LevelRequirement <= character.Level && Classify(item.Template).Kind == kind)
                count += item.Count;
        }

        return count;
    }

    /// <summary>
    /// With a merchant near that sells what the bot is short of, the bot walks up to it and buys
    /// </summary>
    private bool Shop(Character character, DateTime now)
    {
        if (now < _nextShop || character.Inventory.Bag.FreeSlotCount < 2)
            return false;

        Npc merchant = null;
        uint buyId = 0;
        var buyCount = 0;
        foreach (var npc in WorldManager.GetAround<Npc>(character, Config.MerchantRadius))
        {
            if (npc.Template is not { Merchant: true } || npc.IsDead || character.CanAttack(npc))
                continue;

            var goods = NpcManager.Instance.GetGoods(npc.TemplateId);
            if (goods?.Items == null)
                continue;

            foreach (var kind in new[] { BotConsumableKind.Food, BotConsumableKind.HealthPotion, BotConsumableKind.Drink })
            {
                var have = Stock(character, kind);
                var fitting = goods.Items.Select(entry => ItemManager.Instance.GetTemplate(entry.ItemId))
                    .Where(template => template is { Price: > 0 } && template.LevelRequirement <= character.Level && Classify(template).Kind == kind).ToList();
                var index = PickStrength(fitting.ConvertAll(StrengthOf), character.Level);
                if (index < 0)
                    continue;

                var pick = fitting[index];
                var count = BuyCount(have, Config.ConsumableStock, character.Money, pick.Price, Config.ConsumableMoneyPercent);
                if (count <= 0)
                    continue;

                merchant = npc;
                buyId = pick.Id;
                buyCount = count;
                break;
            }

            if (merchant != null)
                break;
        }

        if (merchant == null)
        {
            _nextShop = now + s_shopInterval;
            return false;
        }

        if (character.GetDistanceTo(merchant) > BotMerchant.Reach)
        {
            if (!_shopping)
            {
                // A bot that is following someone or on its way somewhere does not turn off for a merchant
                if (!bot.Mover.IsIdle)
                {
                    _nextShop = now + s_shopInterval;
                    return false;
                }

                _shopping = true;
                _shopDeadline = now + TimeSpan.FromSeconds(40);
                bot.Mover.Goto(merchant.Transform.World.Position);
            }
            else if (now >= _shopDeadline)
            {
                _shopping = false;
                _nextShop = now + TimeSpan.FromMinutes(5);
                return false;
            }

            return true;
        }

        _shopping = false;
        _nextShop = now + s_shopInterval;
        var before = Stock(character, Classify(ItemManager.Instance.GetTemplate(buyId)).Kind);
        BotMerchant.Buy(bot, merchant, buyId, 0, buyCount);

        var got = Stock(character, Classify(ItemManager.Instance.GetTemplate(buyId)).Kind) - before;
        if (got > 0)
            Interlocked.Add(ref s_bought, got);
        return false;
    }

    public void Reset()
    {
        _nextCheck = default;
        _nextShop = default;
        _shopping = false;
        _busy = false;
        _isEating = false;
        Array.Clear(_retryAt);
    }
}
