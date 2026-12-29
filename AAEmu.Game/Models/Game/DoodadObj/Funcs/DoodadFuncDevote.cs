using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj.Templates;
using AAEmu.Game.Models.Game.Items.Actions;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.DoodadObj.Funcs;

/// <summary>
/// Takes donated items, such as Resident Tokens for a community center or materials for a bridge.
/// The object goes on to its next phase when enough donations came together.
/// </summary>
public class DoodadFuncDevote : DoodadFuncTemplate
{
    /// <summary>Donations the next phase takes</summary>
    public int Count { get; set; }
    public uint ItemId { get; set; }
    /// <summary>Items of a single donation</summary>
    public int ItemCount { get; set; }

    public override void Use(BaseUnit caster, Doodad owner, uint skillId, int nextPhase = 0)
    {
        owner.ToNextPhase = false;
        if (caster is not Character character)
            return;

        if (ItemId > 0 && ItemCount > 0 && !character.Inventory.Bag.TryConsumeExact(ItemTaskType.DoodadInteraction, ItemId, ItemCount))
        {
            character.SendErrorMessage(ErrorMessageType.NotEnoughItem);
            return;
        }

        ResidentManager.Instance.NoteDonation(character.Id, skillId);
        if (!AddProgress(owner, Count))
            return;

        Logger.Info($"[DONATE] {character.Name} completed phase {owner.FuncGroupId} of {owner.TemplateId} with {Count} donations of item {ItemId}, next phase {nextPhase}");
        // Repairs have no next phase, for them the object stays as it is
        owner.ToNextPhase = nextPhase > 0;
    }

    /// <summary>
    /// Counts one donation. The client shows what is missing by itself, it only needs the number of donations.
    /// </summary>
    /// <returns>True when this was the last one the phase needed</returns>
    internal static bool AddProgress(Doodad owner, int needed)
    {
        bool complete;
        lock (owner)
        {
            var donations = owner.Data + 1;
            complete = donations >= needed;
            owner.Data = complete ? 0 : donations;
        }

        DonationObjects.Instance.Remember(owner);
        owner.BroadcastPacket(new SCDoodadChangedPacket(owner.ObjId, owner.Data), true);
        return complete;
    }
}
