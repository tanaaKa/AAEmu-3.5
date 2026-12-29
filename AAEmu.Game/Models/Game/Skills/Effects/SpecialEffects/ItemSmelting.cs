using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Containers;
using AAEmu.Game.Models.Game.Mails;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

/// <summary>
/// Refines an item with a refining tool. It costs medals and money and can end in one of three results.
/// </summary>
public class ItemSmelting : SpecialEffectAction
{
    /// <summary>
    /// Checks the costs before the cast, so that no labor is spent on something that cannot work
    /// </summary>
    internal static SkillResult CheckUse(Character character, SkillTemplate skill, SkillItem tool, SkillCastTarget target)
    {
        if (!skill.Effects.Any(effect => effect.Template is SpecialEffect { SpecialEffectTypeId: SpecialType.ItemSmelting }))
            return SkillResult.Success;

        return Check(character, skill, tool, target, out _, out _, out _);
    }

    private static SkillResult Check(Character character, SkillTemplate skill, SkillItem tool, SkillCastTarget target,
        out SmeltingRecipe recipe, out Item toolItem, out Item material)
    {
        recipe = null;
        var bag = character.Inventory.Bag;
        toolItem = bag.GetItemByItemId(tool.ItemId);
        material = target is SkillCastItemTarget itemTarget ? bag.GetItemByItemId(itemTarget.Id) : null;
        if (!AppConfiguration.Instance.ExtraFeatures.ItemSmelting || toolItem == null)
            return SkillResult.Failure;
        if (material == null || !ItemSmeltingGameData.Instance.Exists(material.TemplateId, skill.Id))
            return SkillResult.InvalidTarget;

        var proficiency = character.Actability?.Actabilities.GetValueOrDefault((uint)skill.ActabilityGroupId)?.Point ?? 0;
        recipe = ItemSmeltingGameData.Instance.Find(material.TemplateId, skill.Id, proficiency);
        if (recipe == null)
        {
            character.SendMessage("Your proficiency is too low to refine this item.");
            return SkillResult.Failure;
        }

        if (recipe.Results.Count == 0)
            return SkillResult.Failure;
        if (CountOf(bag, material.TemplateId) < recipe.Amount || recipe.Costs.Any(cost => CountOf(bag, cost.ItemId) < cost.Count))
            return SkillResult.NeedReagent;
        return character.Money < recipe.Money ? SkillResult.NeedMoney : SkillResult.Success;
    }

    private static int CountOf(ItemContainer bag, uint templateId)
    {
        bag.GetAllItemsByTemplate(templateId, -1, out _, out var count);
        return count;
    }

    public override void Execute(BaseUnit caster,
        SkillCaster casterObj,
        BaseUnit target,
        SkillCastTarget targetObj,
        CastAction castObj,
        Skill skill,
        SkillObject skillObject,
        DateTime time,
        int value1,
        int value2,
        int value3,
        int value4)
    {
        if (caster is not Character character || casterObj is not SkillItem tool)
            return;

        // The bag can have changed during the cast
        if (Check(character, skill.Template, tool, targetObj, out var recipe, out var toolItem, out var material) != SkillResult.Success)
        {
            character.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        var bag = character.Inventory.Bag;
        if (!bag.TryConsumeExact(ItemTaskType.Smelting, toolItem.TemplateId, 1, toolItem) ||
            !bag.TryConsumeExact(ItemTaskType.Smelting, material.TemplateId, recipe.Amount, material))
            return;
        foreach (var cost in recipe.Costs)
            bag.TryConsumeExact(ItemTaskType.Smelting, cost.ItemId, cost.Count);
        if (recipe.Money > 0)
            character.SubtractMoney(SlotType.Inventory, recipe.Money, ItemTaskType.Smelting);

        var rolled = recipe.Roll(Random.Shared);
        var result = recipe.Results[rolled];
        var fits = bag.SpaceLeftForItem(result.ItemId) > 0;
        var given = fits
            ? bag.AcquireDefaultItem(ItemTaskType.Smelting, result.ItemId, 1, result.Grade > 0 ? result.Grade : -1)
            : SendByMail(character, result.ItemId);
        if (!given)
            Logger.Error($"Refined item {result.ItemId} could not be given to {character.Name} ({character.Id})");

        bag.GetAllItemsByTemplate(result.ItemId, -1, out var owned, out _);
        character.SendPacket(new SCItemSmeltingResultPacket((sbyte)rolled, !fits, fits ? owned.LastOrDefault()?.Id ?? 0 : 0, result.ItemId));
    }

    private static bool SendByMail(Character character, uint itemId)
    {
        var name = LocalizationManager.Instance.Get("items", "name", itemId, ItemManager.Instance.GetTemplate(itemId)?.Name ?? "");
        var mail = new BaseMail { MailType = MailType.SysExpress, Title = "Refining", ReceiverName = character.Name };
        mail.Header.SenderName = "Refining";
        mail.Header.ReceiverId = character.Id;
        mail.Body.Text = name;
        mail.Body.SendDate = DateTime.UtcNow;
        mail.Body.RecvDate = DateTime.UtcNow;
        return mail.SendWithItem(character.Inventory.MailAttachments, itemId, 1);
    }
}
