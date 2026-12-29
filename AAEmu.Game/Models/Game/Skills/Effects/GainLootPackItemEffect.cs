using AAEmu.Game.Core.Packets;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects;

/*
 * Original Authors: nikes, AAGene, Hexlulz
 * Modified by: ZeromusXYZ
 */

public class GainLootPackItemEffect : EffectTemplate
{
    public uint LootPackId { get; set; }
    public bool ConsumeSourceItem { get; set; }
    public uint ConsumeItemId { get; set; }
    public int ConsumeCount { get; set; }
    public bool InheritGrade { get; set; }

    public override bool OnActionTime => false;
    internal override bool HandlesSourceItemConsumption => ConsumeSourceItem;
    internal override bool HandlesItemTemplateConsumption => !ConsumeSourceItem && ConsumeItemId > 0 && ConsumeCount > 0;

    /// <summary>
    /// Checks a box before it is opened, so that it is not used up without giving its contents
    /// </summary>
    internal static SkillResult CheckUse(Character character, SkillTemplate skill, SkillItem box)
    {
        var packs = skill.Effects.Select(effect => effect.Template).OfType<GainLootPackItemEffect>().ToList();
        if (packs.Count == 0)
            return SkillResult.Success;

        var filled = packs.Select(effect => LootGameData.Instance.GetPack(effect.LootPackId)).Where(pack => pack?.Loots.Count > 0).ToList();
        if (filled.Count == 0)
        {
            // The other effects of an item still work without the loot
            if (skill.Effects.Any(effect => effect.Template is not GainLootPackItemEffect))
                return SkillResult.Success;

            Logger.Warn($"{character.Name} ({character.Id}) kept item {box.ItemTemplateId}, loot pack {packs[0].LootPackId} has no contents");
            character.SendMessage("The contents of this item are not known to the server. You keep the item.");
            return SkillResult.Failure;
        }

        return filled.Sum(pack => pack.CountSlotsNeeded(character)) > character.Inventory.Bag.FreeSlotCount
            ? SkillResult.BagFull
            : SkillResult.Success;
    }

    public override void Apply(BaseUnit caster, SkillCaster casterObj, BaseUnit target, SkillCastTarget targetObj,
        CastAction castObj, EffectSource source, SkillObject skillObject, DateTime time,
        CompressedGamePackets packetBuilder = null)
    {
        // Ignore if not a player
        if (caster is not Character character)
            return;

        // Get Pack data
        var pack = LootGameData.Instance.GetPack(LootPackId);
        if (pack == null || pack.Loots.Count <= 0)
            return;

        // TODO: Find the related ActAbility
        var actAbility = ActabilityType.None;

        if (!ConsumeSourceItem && (ConsumeCount == 0 || casterObj is not SkillItem))
        {
            // the tractor collects water
            if (ConsumeItemId > 0 && ConsumeCount > 0 &&
                !character.Inventory.Bag.TryConsumeExact(ItemTaskType.ConsumeSkillSource, ConsumeItemId, ConsumeCount))
                return;
            pack.GiveLootPack(character, actAbility, ItemTaskType.SkillEffectGainItem);
            Logger.Debug($"GainLootPackItemEffect {LootPackId}");
            return;
        }

        if (casterObj is not SkillItem skillItem)
            return;

        var sourceItem = character.Inventory.Bag.GetItemByItemId(skillItem.ItemId);
        if (sourceItem == null || sourceItem.OwnerId != character.Id)
        {
            Logger.Warn($"Invalid loot result items {skillItem.ItemId} in lootpack {LootPackId}");
            return;
        }

        //Get the source item's grade if we need to inherit it  
        byte? inheritedGrade = InheritGrade ? sourceItem.Grade : null;

        // The contents are known before anything is used up, so that nothing is lost when they do not fit
        var contents = pack.GeneratePack(character, actAbility, inheritedGrade);
        if (!LootPack.CanGive(character, contents, SlotsFreed(character, sourceItem)))
        {
            character.SendErrorMessage(ErrorMessageType.BagFull);
            return;
        }

        if (ConsumeSourceItem)
        {
            if (!sourceItem.CanDestroy() ||
                !character.Inventory.Bag.TryConsumeExact(ItemTaskType.ConsumeSkillSource, sourceItem.TemplateId, 1, sourceItem))
                return;
        }
        else
        {
            character.Inventory.Bag.ConsumeItem(ItemTaskType.ConsumeSkillSource, ConsumeItemId, ConsumeCount, null);
        }

        // Give the results
        if (pack.GiveLootPack(character, actAbility, ItemTaskType.SkillEffectGainItem, contents) &&
            ConsumeSourceItem && source?.Skill != null && character.ConditionChance)
            character.ItemUse(sourceItem);

        Logger.Debug($"GainLootPackItemEffect {LootPackId}");
    }

    /// <summary>The bag slots that become free when the box or what it asks for is used up</summary>
    private int SlotsFreed(Character character, Item sourceItem)
    {
        if (ConsumeSourceItem)
            return sourceItem.Count == 1 ? 1 : 0;

        character.Inventory.Bag.GetAllItemsByTemplate(ConsumeItemId, -1, out var stacks, out var owned);
        return owned <= ConsumeCount ? stacks.Count : 0;
    }
}
