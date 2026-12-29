using System.Collections.Concurrent;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Templates;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Templates;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Has a bot open the coinpurses and unidentified items it finds. In 3.5 that is nearly all that monsters drop,
/// and without it a bot gets neither the money nor the goods it could sell.
/// </summary>
public class BotBoxes(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>Contents need room, and loot and quest rewards do as well</summary>
    private const int MinFreeSlots = 3;

    /// <summary>A kind of box that did not open is left alone for this long</summary>
    private static readonly TimeSpan s_refusedFor = TimeSpan.FromHours(1);

    private static int s_opened;
    private static int s_refused;

    private readonly Dictionary<uint, DateTime> _refusedUntil = [];
    private static readonly ConcurrentDictionary<uint, bool> s_boxes = new();

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For the bot list</summary>
    public static string Diagnostics => $"{s_opened} boxes and purses opened, {s_refused} refused";

    /// <summary>
    /// Whether an item is a box for its finder. One that can be sold closed is left to the auction house.
    /// </summary>
    public static bool IsBox(ItemTemplate template, SkillTemplate skill)
    {
        if (template == null || skill == null || template.LootQuestId != 0)
            return false;
        if (template.Sellable && template.BindType != ItemBindType.BindOnPickup)
            return false;

        // Something that is not used up when it is opened would give its contents without end
        return skill.Effects.Any(effect => effect.Template is GainLootPackItemEffect loot
                                           && (loot.ConsumeSourceItem || template.UseSkillAsReagent || (effect.ConsumeSourceItem && effect.ConsumeItemCount > 0)));
    }

    /// <summary>
    /// Whether a box can hold money or goods for sale. Kits with vehicles and bound gear only fill the bag.
    /// </summary>
    public static bool IsWorthOpening(IEnumerable<ItemTemplate> contents) =>
        contents.Any(content => content != null && (content.Id == (uint)ItemConstants.Coins || BotTrader.CanSell(content, false, false)));

    private static bool IsBox(ItemTemplate template) => template.UseSkillId > 0 && s_boxes.GetOrAdd(template.Id, _ =>
    {
        var skill = SkillManager.Instance.GetSkillTemplate(template.UseSkillId);
        return IsBox(template, skill) && IsWorthOpening(skill.Effects.Select(effect => effect.Template).OfType<GainLootPackItemEffect>()
            .SelectMany(effect => LootGameData.Instance.GetPack(effect.LootPackId)?.Loots ?? [])
            .Select(loot => ItemManager.Instance.GetTemplate(loot.ItemId)));
    });

    /// <summary>
    /// Opens one box from the bag. Called every few seconds while the bot is not fighting.
    /// </summary>
    public void Update(Character character, DateTime now)
    {
        if (!Config.OpenBoxes || character.SkillTask != null || character.IsInBattle || character.Inventory.Bag.FreeSlotCount < MinFreeSlots)
            return;

        var questItems = (HashSet<uint>)null;
        foreach (var item in character.Inventory.Bag.Items.ToList())
        {
            var template = item?.Template;
            if (template == null || !IsBox(template) || template.LevelRequirement > character.Level || now < _refusedUntil.GetValueOrDefault(template.Id))
                continue;

            questItems ??= BotOutfitter.QuestItems(character);
            if (questItems.Contains(template.Id) || !BotGatherer.EnsureLabor(character, template.UseSkillId))
                continue;

            if (BotPointShopper.Use(character, item))
            {
                Interlocked.Increment(ref s_opened);
                return;
            }

            _refusedUntil[template.Id] = now + s_refusedFor;
            if (Interlocked.Increment(ref s_refused) <= 10)
                Logger.Info($"Bot {bot.Name} could not open item {template.Id}");
            return;
        }
    }
}
