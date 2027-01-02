using System.Collections.Concurrent;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// A time of rest for single players, remembered by the id of the character so that it outlasts a relog
/// </summary>
public class PlayerCooldown
{
    private readonly ConcurrentDictionary<uint, DateTime> _until = new();

    /// <summary>Starts the rest or makes it longer, never shorter</summary>
    /// <returns>False when the player rested already or there is no rest</returns>
    public bool Begin(uint characterId, DateTime now, double minutes)
    {
        if (minutes <= 0)
            return false;

        foreach (var (id, end) in _until)
        {
            if (end <= now)
                _until.TryRemove(id, out _);
        }

        var until = now + TimeSpan.FromMinutes(minutes);
        var isNew = !_until.ContainsKey(characterId);
        _until.AddOrUpdate(characterId, until, (_, old) => old > until ? old : until);
        return isNew;
    }

    public bool IsActive(uint characterId, DateTime now) => Left(characterId, now) > TimeSpan.Zero;

    /// <summary>How long the rest still lasts, zero when there is none</summary>
    public TimeSpan Left(uint characterId, DateTime now)
    {
        return _until.TryGetValue(characterId, out var until) && until > now ? until - now : TimeSpan.Zero;
    }

    /// <summary>Everybody who rests right now</summary>
    public List<(uint CharacterId, TimeSpan Left)> All(DateTime now)
    {
        return _until.Where(rest => rest.Value > now).Select(rest => (rest.Key, rest.Value - now)).ToList();
    }
}
