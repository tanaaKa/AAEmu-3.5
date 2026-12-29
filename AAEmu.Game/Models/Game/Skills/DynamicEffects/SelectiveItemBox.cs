using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Skills.Static;
using NLog;

namespace AAEmu.Game.Models.Game.Skills.DynamicEffects;

/// <summary>
/// Boxes that let the player choose what they give
/// </summary>
public static class SelectiveItemBox
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Takes the box and gives the chosen items. The box stays when anything speaks against it.
    /// </summary>
    public static bool Open(Character character, SlotType slotType, byte slot, IReadOnlyList<uint> picks)
    {
        if (character == null)
            return false;

        var bag = character.Inventory.Bag;
        var box = slotType == SlotType.Inventory ? bag.GetItemBySlot(slot) : null;
        var skillId = box?.Template.UseSkillId ?? 0;
        var choice = skillId > 0 ? SkillManager.Instance.GetSelectiveItem(skillId) : null;
        var chosen = Choose(choice, picks);
        if (chosen == null || box.OwnerId != character.Id)
        {
            Logger.Warn($"[BOX] {character.Name} chose {string.Join(", ", picks)} from item {box?.TemplateId ?? 0} in {slotType} {slot}, which offers {choice?.ItemSelections.Count ?? 0} items");
            character.SendErrorMessage(ErrorMessageType.ItemCannotUse);
            return false;
        }

        if (character.IsDead || !box.CanDestroy() || !MeetsRequirements(character, box, skillId))
        {
            character.SendErrorMessage(ErrorMessageType.ItemCannotUse);
            return false;
        }

        // The last box of a stack makes room for what it gives
        var boxes = Math.Max(1, choice.ConsumeItemCount);
        var freeSlots = bag.FreeSlotCount + (box.Count == boxes ? 1 : 0);
        if (chosen.Sum(entry => SlotsNeeded(bag.SpaceLeftForItem((uint)entry.Item), bag.FreeSlotCount, entry)) > freeSlots)
        {
            character.SendErrorMessage(ErrorMessageType.BagFull);
            return false;
        }

        if (chosen.Any(entry => !bag.CheckPickupLimit(ItemManager.Instance.GetTemplate((uint)entry.Item), entry.Count)))
            return false;

        if (!bag.TryConsumeExact(ItemTaskType.ConsumeSkillSource, box.TemplateId, boxes, box))
        {
            character.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return false;
        }

        foreach (var entry in chosen)
        {
            if (bag.AcquireDefaultItem(ItemTaskType.SkillEffectGainItem, (uint)entry.Item, entry.Count))
                Logger.Info($"[BOX] {character.Name} got {entry.Count} x item {entry.Item} from item {box.TemplateId}");
            else
                Logger.Error($"[BOX] {character.Name} did not get {entry.Count} x item {entry.Item} from item {box.TemplateId}");
        }

        character.ItemUse(box);
        return true;
    }

    /// <summary>
    /// The entries for the places the player picked, or null when the box does not allow them
    /// </summary>
    internal static List<ItemSelection> Choose(SelectiveItem choice, IReadOnlyList<uint> picks)
    {
        if (choice == null || picks.Count == 0 || picks.Count != choice.Select || picks.Distinct().Count() != picks.Count)
            return null;
        if (picks.Any(pick => pick < 1 || pick > choice.ItemSelections.Count))
            return null;

        return picks.Select(pick => choice.ItemSelections[(int)pick - 1]).ToList();
    }

    private static bool MeetsRequirements(Character character, Item box, uint skillId)
    {
        if (box.Template.LevelRequirement > character.Level)
            return false;

        var skill = SkillManager.Instance.GetSkillTemplate(skillId);
        return skill == null || UnitRequirementsGameData.Instance
            .CanUseSkill(skill, character, new SkillItem(character.ObjId, box.Id, box.TemplateId)).ResultKey == SkillResultKeys.ok;
    }

    /// <summary>
    /// Empty slots an entry takes after the open stacks of the same item are filled
    /// </summary>
    private static int SlotsNeeded(int space, int freeSlots, ItemSelection entry)
    {
        var maxCount = Math.Max(1, ItemManager.Instance.GetTemplate((uint)entry.Item)?.MaxCount ?? 1);
        var inOpenStacks = space - freeSlots * maxCount;
        return (Math.Max(0, entry.Count - inOpenStacks) + maxCount - 1) / maxCount;
    }
}
