using System.Runtime.CompilerServices;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Units;
using NLog;

namespace AAEmu.Game.Models.Game.World.Zones;

/// <summary>
/// Tells a player why an attack on an enemy player was refused and corrects the zone state the client shows
/// </summary>
public static class ZonePeaceNotice
{
    private static readonly TimeSpan s_pause = TimeSpan.FromSeconds(10);
    private static readonly ConditionalWeakTable<Character, StrongBox<DateTime>> s_lastNotices = [];
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    public static void Tell(Character player, BaseUnit target)
    {
        var last = s_lastNotices.GetOrCreateValue(player);
        var now = DateTime.UtcNow;
        if (now - last.Value < s_pause)
            return;
        last.Value = now;

        var place = ZoneManager.Instance.IsAtPeace(player.Transform.ZoneId) ? player.Transform : target.Transform;
        var zone = ZoneManager.Instance.GetZoneByKey(place.ZoneId);
        var conflict = ZoneManager.Instance.GetZoneGroupById(zone?.GroupId ?? 0)?.Conflict;
        Logger.Info($"Peace in zone {place.ZoneId} keeps {player.Name} in zone {player.Transform.ZoneId} from attacking {target.Name} in zone {target.Transform.ZoneId}, state {conflict?.CurrentZoneState.ToString() ?? "always peace"} until {conflict?.NextStateTime:HH:mm:ss}");

        if (conflict != null)
            player.SendPacket(new SCConflictZoneStatePacket(conflict.ZoneGroupId, conflict.CurrentZoneState, conflict.NextStateTime));
        player.SendMessage(Describe(zone == null ? null : BotChatter.ZoneName(zone.GroupId),
            ZoneManager.Instance.IsPeaceZone(place.ZoneId) ? null : conflict?.NextStateTime - now));
    }

    /// <param name="zoneName">Name of the zone as players know it</param>
    /// <param name="left">Time until the peace ends, nothing for a zone that always has peace</param>
    internal static string Describe(string zoneName, TimeSpan? left)
    {
        var place = string.IsNullOrEmpty(zoneName) ? "This zone" : zoneName;
        return left is { } time
            ? $"{place} is at peace for another {Math.Max(1, (int)Math.Ceiling(time.TotalMinutes))} minutes, players cannot fight there."
            : $"{place} is a peace zone, players cannot fight there.";
    }
}
