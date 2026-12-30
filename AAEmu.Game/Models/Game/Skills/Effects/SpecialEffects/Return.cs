using System.Numerics;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Teleport;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World.Transform;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.Skills.Effects.SpecialEffects;

public class Return : SpecialEffectAction
{
    /// <summary>
    /// Checks a teleport item before it is used, so that it is not used up without moving its owner
    /// </summary>
    internal static SkillResult CheckUse(Character character, SkillTemplate skill, SkillItem item)
    {
        // The effect falls back to the way out of a dungeon
        if (character.MainWorldPosition != null)
            return SkillResult.Success;

        foreach (var effect in skill.Effects)
        {
            if (effect.Template is not SpecialEffect { SpecialEffectTypeId: SpecialType.Return, Value1: > 0 } teleport ||
                PortalManager.Instance.GetWorldGatesById((uint)teleport.Value1) != null)
                continue;

            Logger.Warn($"{character.Name} ({character.Id}) kept item {item.ItemTemplateId}, destination {teleport.Value1} is missing in worldgates.json");
            character.SendMessage("The server does not know this destination yet. You keep the item.");
            return SkillResult.Failure;
        }

        return SkillResult.Success;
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
        // TODO ...
        if (caster is Character) { Logger.Info("Special effects: Return value1 {0}, value2 {1}, value3 {2}, value4 {3}", value1, value2, value3, value4); }

        if (caster is not Character character) { return; }
        uint returnPointId;
        Portal trp;

        // first check for an entry in the return book
        if (value1 == 0)
        {
            // Memory Tome for Recall skill
            returnPointId = PortalManager.Instance.GetDistrictReturnPoint(character.ReturnDistrictId, character.Faction.Id);
            trp = PortalManager.Instance.GetRecallById(returnPointId);
            if (returnPointId == 0) { return; }
        }
        else
        {
            // Worldgates
            returnPointId = (uint)value1;
            trp = PortalManager.Instance.GetWorldGatesById(returnPointId);
        }

        if (IsInSameDungeon(character, trp))
        {
            MoveInsideDungeon(character, trp);
            return;
        }

        if (trp != null)
        {
            // return to main_world
            character.DisabledSetPosition = true;
            character.SendPacket(
                new SCLoadInstancePacket(
                    1,
                    trp.ZoneId,
                    trp.X,
                    trp.Y,
                    trp.Z,
                    0,
                    0,
                    trp.Yaw.DegToRad()
                )
            );

            character.Transform = new Transform(
                character,
                null,
                trp.ZoneId,
                0,
                trp.X,
                trp.Y,
                trp.Z,
                trp.Yaw.DegToRad());
            //character.MainWorldPosition = null; // we will not delete the return point to the main world
        }
        else if (character.MainWorldPosition != null)
        {
            character.DisabledSetPosition = true;
            character.SendPacket(
                new SCLoadInstancePacket(
                    character.MainWorldPosition.InstanceId,
                    character.MainWorldPosition.ZoneId,
                    character.MainWorldPosition.World.Position.X,
                    character.MainWorldPosition.World.Position.Y,
                    character.MainWorldPosition.World.Position.Z,
                    character.MainWorldPosition.World.Rotation.X.DegToRad(),
                    character.MainWorldPosition.World.Rotation.Y.DegToRad(),
                    character.MainWorldPosition.World.Rotation.Z.DegToRad()
                )
            );

            character.Transform = character.MainWorldPosition.Clone(character);
            //character.MainWorldPosition = null; // we will not delete the return point to the main world
        }

        if (trp == null)
        {
            Logger.Info($"Return: Need to add information to worldgates.json:\r\n" +
                        $"        \"Id\": {value1}\r\n" +
                        $"        \"ZoneId\": {character.Transform.ZoneId},\r\n" +
                        $"        \"X\": {character.Transform.World.Position.X},\r\n" +
                        $"        \"Y\": {character.Transform.World.Position.Y},\r\n" +
                        $"        \"Z\": {character.Transform.World.Position.Z},\r\n" +
                        $"        \"Yaw\": {character.Transform.World.Rotation.Z},\r\n" +
                        $"        \"SubZoneId\": {character.SubZoneId}\r\n" +
                        $"The coordinates need to be set correctly, these are just an example.");
            // Without a word the item looks broken for no reason
            if (value1 > 0 && character.MainWorldPosition == null)
                character.SendMessage("The server does not know this destination yet, so you were not moved.");
            return;
        }

        caster.DisabledSetPosition = true;
        character.SendPacket(
            new SCTeleportUnitPacket(
            TeleportReason.MoveToLocation,
            0,
            trp.X,
            trp.Y,
            trp.Z,
            trp.Yaw.DegToRad()));
    }

    /// <summary>
    /// Tells if the destination is a room of the dungeon the player is in.
    /// The versions of a dungeon share their portals, so the room may be listed under the zone of the other version.
    /// </summary>
    internal static bool IsInSameDungeon(Character character, Portal destination) =>
        destination != null && character.Transform.InstanceId != WorldManager.DefaultInstanceId &&
        character.ParentWorld?.Template is { } template &&
        (template.ZoneKeys.Contains(destination.ZoneId) || !IsInOpenWorld(destination.ZoneId));

    private static bool IsInOpenWorld(uint zoneKey) =>
        WorldManager.Instance.GetWorld(WorldManager.DefaultInstanceId)?.Template?.ZoneKeys.Contains(zoneKey) != false;

    /// <summary>
    /// Moves the player to another room without leaving the dungeon
    /// </summary>
    private static void MoveInsideDungeon(Character character, Portal destination)
    {
        var yaw = destination.Yaw.DegToRad();
        character.ForceDismount();
        character.DisabledSetPosition = true;
        var template = character.ParentWorld.Template;
        if (template.ZoneKeys.Contains(destination.ZoneId))
            character.Transform.ZoneId = destination.ZoneId;
        else if (WorldManager.Instance.GetZoneId(template, destination.X, destination.Y) is > 0 and var ownZoneId)
            character.Transform.ZoneId = ownZoneId;
        character.Transform.Local.SetPosition(new Vector3(destination.X, destination.Y, destination.Z), new Vector3(0f, 0f, yaw));
        WorldManager.Instance.AddVisibleObject(character);
        character.SendPacket(new SCTeleportUnitPacket(TeleportReason.MoveToLocation, 0, destination.X, destination.Y, destination.Z, yaw));
    }
}
