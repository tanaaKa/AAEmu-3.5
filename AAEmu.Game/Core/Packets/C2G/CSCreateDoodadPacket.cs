using System.Numerics;
using AAEmu.Commons.Network;
using AAEmu.Commons.Utils;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.UnitManagers;
using AAEmu.Game.Core.Network.Game;
using AAEmu.Game.Models.Game;
using AAEmu.Game.Models.Game.CommonFarm.Static;

namespace AAEmu.Game.Core.Packets.C2G;

public class CSCreateDoodadPacket() : GamePacket(CSOffsets.CSCreateDoodadPacket, 5)
{
    public override void Read(PacketStream stream)
    {
        var id = stream.ReadUInt32();
        var x = Helpers.ConvertLongX(stream.ReadInt64());
        var y = Helpers.ConvertLongY(stream.ReadInt64());
        var z = stream.ReadSingle();
        var zRot = stream.ReadSingle();
        var scale = stream.ReadSingle();
        var itemId = stream.ReadUInt64();

        var character = Connection.ActiveChar;
        Logger.Debug($"CreateDoodad, Id: {id}, X: {x}, Y: {y}, Z: {z}, zRot: {zRot}  ItemId: {itemId}");

        var item = character.Inventory.GetItemById(itemId);
        if (item == null)
        {
            Logger.Warn($"CreateDoodad, {character.Name} provided an invalid ItemId: {itemId}");
            return;
        }

        if (!ItemManager.Instance.GetItemIdsFromDoodad(id).Contains(item.TemplateId))
        {
            Logger.Warn($"CreateDoodad, {character.Name} tried to place {id} with item {item.TemplateId}, which does not place it");
            return;
        }

        // Planting costs the labor of the item's skill, except on a public farm and on a property
        var useSkill = SkillManager.Instance.GetSkillTemplate(item.Template.UseSkillId);
        var laborCost = useSkill == null ? 0 : character.Actability.GetLaborCost(useSkill.ConsumeLaborPower, useSkill.ActabilityGroupId);

        var pos = new Vector3(x, y, z);
        var farmType = PublicFarmManager.Instance.InPublicFarm(character.ParentWorld.Template, pos)
            ? PublicFarmManager.Instance.GetFarmType(character.ParentWorld, pos)
            : FarmType.Invalid;
        if (farmType != FarmType.Invalid)
        {
            if (!PublicFarmManager.Instance.CanPlace(character, farmType, id))
                return;

            laborCost = 0;
        }

        var house = HousingManager.Instance.GetHouseAtLocation(x, y);
        if (house != null)
        {
            if (!house.AllowedToInteract(character))
            {
                character.SendErrorMessage(ErrorMessageType.NoPerm);
                return;
            }

            laborCost = 0;
        }

        if (character.LaborPower < laborCost)
        {
            character.SendErrorMessage(ErrorMessageType.LaborPowerNeeded);
            return;
        }

        var doodad = DoodadManager.Instance.CreatePlayerDoodad(character, id, x, y, z, zRot, scale, itemId, farmType);
        if (doodad != null && laborCost > 0)
            character.ChangeLabor((short)-laborCost, 0);
    }
}
