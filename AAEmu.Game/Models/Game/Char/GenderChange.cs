using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Models.Game.Items;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Skills;

using NLog;

namespace AAEmu.Game.Models.Game.Char;

/// <summary>
/// The Gender Swap Certificate. The character gets the default look of the other gender and sees it after the next login.
/// </summary>
public static class GenderChange
{
    private const int BodyPartCount = 7;

    private static readonly Logger Logger = LogManager.GetCurrentClassLogger();

    public static Gender Other(Gender gender) => gender == Gender.Male ? Gender.Female : Gender.Male;

    /// <summary>
    /// Why the gender cannot be changed now
    /// </summary>
    internal static ErrorMessageType Check(Character character)
    {
        // The client still shows the old gender until the next login
        if (character.GenderChanged)
            return ErrorMessageType.AlreadyGenderTransfered;

        var gender = (byte)Other(character.Gender);
        if (character.Equipment.Items.Exists(item => item.Slot is < (int)EquipmentItemSlot.Face or > (int)EquipmentItemSlot.Beard &&
                item.Template.CharGender != 0 && item.Template.CharGender != gender))
            return ErrorMessageType.GenderTransferAsGenderEquipment;

        return character.Inventory.Bag.Items.Exists(item => item.TemplateId == (uint)ItemConstants.GenderSwapCertificate)
            ? ErrorMessageType.NoErrorMessage
            : ErrorMessageType.NotEnoughItem;
    }

    public static bool Apply(Character character)
    {
        if (!AppConfiguration.Instance.ExtraFeatures.GenderChange)
        {
            character.SendMessage("The gender change is switched off on this server.");
            return false;
        }

        var error = Check(character);
        if (error != ErrorMessageType.NoErrorMessage)
        {
            character.SendErrorMessage(error);
            return false;
        }

        // Fairies and Returned only exist with one gender
        var gender = Other(character.Gender);
        var template = CharacterManager.Instance.GetTemplateOrNull(character.Race, gender);
        var look = template == null ? null : NpcManager.Instance.GetCustomLook(template.DefaultCustomId);
        if (look == null || look.ModelId != template.ModelId)
        {
            character.SendMessage("Your race has no other gender.");
            return false;
        }

        if (!character.Inventory.Bag.TryConsumeExact(ItemTaskType.EditCosmetic, (uint)ItemConstants.GenderSwapCertificate, 1))
            return false;

        for (var i = 0; i < BodyPartCount; i++)
        {
            var slot = EquipmentItemSlot.Face + (byte)i;
            var itemId = slot switch
            {
                EquipmentItemSlot.Face when template.FaceItemId > 0 => template.FaceItemId,
                EquipmentItemSlot.Hair => look.HairId,
                EquipmentItemSlot.Horns => look.HornId,
                _ => template.Items[i]
            };
            ReplaceBodyPart(character, slot, itemId);
        }

        character.Gender = gender;
        character.ModelId = template.ModelId;
        character.ModelParams = look.ToModelParams();
        character.GenderChanged = true;
        Logger.Info($"{character.Name} ({character.Id}) changed the gender to {gender}");
        character.SendMessage("Your gender has been changed. Log in again to see your new look.");
        return true;
    }

    private static void ReplaceBodyPart(Character character, EquipmentItemSlot slot, uint itemId)
    {
        var old = character.Equipment.GetItemBySlot((int)slot);
        if (old?.TemplateId == itemId)
            return;

        old?.HoldingContainer.RemoveItem(ItemTaskType.Invalid, old, true);
        if (itemId > 0 && !character.Equipment.AcquireDefaultItemEx(ItemTaskType.Invalid, itemId, 1, -1, out _, out _, character.Id, (int)slot))
            Logger.Error($"Body part {itemId} for slot {slot} could not be given to {character.Name} ({character.Id})");
    }
}
