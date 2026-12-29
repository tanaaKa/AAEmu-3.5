using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj.Funcs;
using AAEmu.Game.Models.Game.DoodadObj.Static;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.Game.Models.Game.Items.Containers;

namespace AAEmu.Game.Models.Game.DoodadObj;

public class DoodadCoffer : Doodad
{
    public int Capacity { get; set; }

    /// <summary>Only set for chests that nobody but the owner can open</summary>
    public DoodadFuncPrivateCoffer PrivateCoffer { get; init; }

    public CofferContainer ItemContainer
    {
        get => _itemContainer;
        set
        {
            _itemContainer = value;
            if (value == null)
                return;

            value.Coffer = this;
            value.CofferType = PrivateCoffer != null ? ChestType.Otherworldly : ChestType.Chest;
        }
    }
    private CofferContainer _itemContainer;

    /// <summary>
    /// The character looking into the chest. Somebody who left the game without closing it no longer counts.
    /// </summary>
    public Character OpenedBy
    {
        get => _openedBy is { IsOnline: true } ? _openedBy : null;
        set => _openedBy = value;
    }
    private Character _openedBy;

    public void InitializeCoffer(uint playerId)
    {
        ItemContainer = ItemManager.Instance.NewCofferContainer(playerId);
        ItemContainer.ContainerSize = Capacity;
    }

    public override bool AllowRemoval()
    {
        return (ItemContainer == null || ItemContainer.Items.Count <= 0) && base.AllowRemoval();
    }

    public override void Delete()
    {
        if (IsPersistent)
            ItemContainer?.Delete();
        base.Delete();
    }

    /// <summary>
    /// Whether the character may look into the chest. Chests that stand on a ship or in the world stay open to everybody.
    /// </summary>
    public bool CanOpen(Character character)
    {
        return PrivateCoffer == null && OwnerType != DoodadOwnerType.Housing || AllowedToInteract(character);
    }

    public override bool AllowedToInteract(Character character)
    {
        if (PrivateCoffer != null)
            return character.Id == OwnerId && base.AllowedToInteract(character);

        var permission = (HousingPermission)Data;
        if (permission == HousingPermission.Public)
            return base.AllowedToInteract(character);

        // Try to cache the owner Character if it's already in the world to make lookups faster
        var owner = WorldManager.Instance.GetCharacterById(OwnerId);

        switch (permission)
        {
            case HousingPermission.Private:
                if (ItemContainer?.CofferType == ChestType.Otherworldly)
                    return character.Id == OwnerId && base.AllowedToInteract(character);
                var ownerAccountId = NameManager.Instance.GetCharacterAccount(OwnerId);
                return character.AccountId == ownerAccountId && base.AllowedToInteract(character);
            case HousingPermission.Family:
                var ownerFamily = owner?.Family ?? FamilyManager.Instance.GetFamilyOfCharacter(OwnerId);
                return ownerFamily != 0 && character.Family != 0 && ownerFamily == character.Family && base.AllowedToInteract(character);
            case HousingPermission.Guild:
                var ownerGuild = owner?.Expedition?.Id ?? ExpeditionManager.Instance.GetExpeditionOfCharacter(OwnerId);
                return ownerGuild != 0 && character.Expedition != null && character.Expedition.Id != 0 && character.Expedition.Id == ownerGuild && base.AllowedToInteract(character);
            case HousingPermission.Public:
            default:
                return base.AllowedToInteract(character);
        }
    }

    public override ulong GetItemContainerId()
    {
        return ItemContainer?.ContainerId ?? 0;
    }
}
