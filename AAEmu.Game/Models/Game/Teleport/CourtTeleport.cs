using System.Numerics;

using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.Game.Models.Game.Teleport;

/// <summary>
/// Takes a character to the cell, the dock, a jury seat or the jail, all of which are in the main world
/// </summary>
internal static class CourtTeleport
{
    internal static void Apply(Character character, TeleportReason reason, Vector3 position, float yaw)
    {
        // Somebody who sits on a chair would keep it, and the client moves them in relation to it
        character.LeaveSeat();
        character.ForceDismount();
        character.DisabledSetPosition = true;

        var world = WorldManager.Instance.GetWorld(WorldManager.DefaultInstanceId);
        var zoneId = world?.Template == null ? 0 : WorldManager.Instance.GetZoneId(world.Template, position.X, position.Y);
        if (zoneId == 0)
            zoneId = character.Transform.ZoneId;

        if (character.Transform.InstanceId == WorldManager.DefaultInstanceId)
        {
            character.Transform.ZoneId = zoneId;
            character.Transform.Local.SetPosition(position, new Vector3(0f, 0f, yaw));
        }
        else
        {
            character.SendPacket(new SCLoadInstancePacket(world?.Template?.Id ?? 0, zoneId, position.X, position.Y, position.Z, 0f, 0f, yaw));
            character.Transform = new Transform(character, null, zoneId, WorldManager.DefaultInstanceId, position.X, position.Y, position.Z, yaw);
        }

        WorldManager.Instance.AddVisibleObject(character);
        character.SendPacket(new SCTeleportUnitPacket(reason, 0, position.X, position.Y, position.Z, yaw));
    }
}
