using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Items.Loots;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

/// <summary>
/// Opens a crate with its key. Every cast opens one crate.
/// </summary>
public class GainGachaLootPackItem : SpecialEffectAction
{
    /// <summary>
    /// Checks before the cast that there is a crate and a key for it
    /// </summary>
    internal static SkillResult CheckUse(Character character, SkillTemplate skill, SkillItem source, SkillCastTarget target)
    {
        if (!skill.Effects.Any(effect => effect.Template is SpecialEffect { SpecialEffectTypeId: SpecialType.GainGachaLootPackItem }))
            return SkillResult.Success;

        if (!AppConfiguration.Instance.ExtraFeatures.KeyCrates || !Find(character, source, target, out var crate, out var key))
            return SkillResult.Failure;
        if (key != null)
            return SkillResult.Success;

        character.SendMessage("You have no key for this crate.");
        Logger.Info($"[CRATE] {character.Name} has no key for crate {crate.TemplateId}");
        return SkillResult.NeedReagent;
    }

    /// <summary>
    /// Finds the crate and its key. The client names one or both of them, a missing key is looked up in the bag.
    /// </summary>
    internal static bool Find(Character character, SkillItem source, SkillCastTarget target, out Item crate, out Item key)
    {
        var bag = character.Inventory.Bag;
        var named = new List<Item> { bag.GetItemByItemId(source.ItemId) };
        if (target is SkillCastItemTarget itemTarget)
            named.Add(bag.GetItemByItemId(itemTarget.Id));

        key = null;
        crate = named.Find(item => item != null && KeyCrateGameData.Instance.IsCrate(item.TemplateId));
        if (crate == null)
            return false;

        var keys = KeyCrateGameData.Instance.GetKeys(crate.TemplateId);
        key = named.Find(item => item != null && keys.Contains(item.TemplateId)) ??
              bag.Items.Find(item => keys.Contains(item.TemplateId));
        return true;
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
        if (caster is not Character character || casterObj is not SkillItem source)
            return;

        if (!Find(character, source, targetObj, out var crate, out var key) || key == null)
        {
            Refuse(character, ErrorMessageType.NotEnoughItem);
            return;
        }

        // The contents are known before anything is used up, so that nothing is lost when they do not fit
        var pack = KeyCrateGameData.Instance.GetContents(crate.TemplateId);
        var contents = pack?.GeneratePack(character, ActabilityType.None) ?? [];
        var slotsFreed = (crate.Count == 1 ? 1 : 0) + (key.Count == 1 ? 1 : 0);
        if (contents.Count == 0 || !LootPack.CanGive(character, contents, slotsFreed))
        {
            Refuse(character, contents.Count == 0 ? ErrorMessageType.NotEnoughItem : ErrorMessageType.BagFull);
            return;
        }

        var bag = character.Inventory.Bag;
        if (!bag.TryConsumeExact(ItemTaskType.ConsumeSkillSource, crate.TemplateId, 1, crate) ||
            !bag.TryConsumeExact(ItemTaskType.ConsumeSkillSource, key.TemplateId, 1, key))
            return;

        pack.GiveLootPack(character, ActabilityType.None, ItemTaskType.SkillEffectGainItem, contents);

        // Copies without an id only describe the contents to the client, money shows up on its own
        var shown = contents.Where(content => content.itemId != (uint)ItemConstants.Coins)
            .Select(content => ItemManager.Instance.Create(content.itemId, content.count, content.grade, false)).Where(item => item != null).ToList();
        Logger.Info($"[CRATE] {character.Name} opened crate {crate.TemplateId}, contents {string.Join(", ", contents.Select(content => $"{content.itemId} x{content.count}"))}");
        character.SendPacket(new SCGachaLootPackItemResultPacket(ErrorMessageType.NoErrorMessage, shown, true));
        character.SendPacket(new SCGachaLootPackItemLogPacket(shown));
    }

    private static void Refuse(Character character, ErrorMessageType error)
    {
        character.SendPacket(new SCGachaLootPackItemResultPacket(error, [], true));
        character.SendErrorMessage(error);
    }
}
