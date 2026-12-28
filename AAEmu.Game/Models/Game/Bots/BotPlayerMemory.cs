namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// What a bot and a player did together last
/// </summary>
public enum BotBond
{
    Talked,
    Traded,
    Grouped,
    BeatPlayer,
    LostToPlayer
}

/// <summary>What happened to a player since the last look</summary>
public enum BotPlayerNews
{
    CameBack,
    LeveledUp
}

/// <summary>
/// What bots remember about players: who they went on the road with, traded with or fought, who came back after a
/// break and who gained a level. Kept until the server stops.
/// </summary>
public class BotPlayerMemory
{
    private const int MaxBonds = 5000;

    /// <summary>Somebody who was gone for less than this only changed characters or had a bad connection</summary>
    private static readonly TimeSpan s_awayFor = TimeSpan.FromMinutes(10);

    private readonly Dictionary<(uint Bot, uint Player), (BotBond Bond, DateTime At)> _bonds = [];
    private readonly Dictionary<uint, (int Level, DateTime SeenAt)> _seen = [];
    private readonly Lock _lock = new();

    public void Met(uint botId, uint playerId, BotBond bond, DateTime now)
    {
        lock (_lock)
        {
            // A few words do not make anybody forget a duel
            if (bond == BotBond.Talked && _bonds.TryGetValue((botId, playerId), out var old) && old.Bond != BotBond.Talked)
                return;

            if (_bonds.Count >= MaxBonds)
            {
                foreach (var key in _bonds.OrderBy(entry => entry.Value.At).Take(MaxBonds / 5).Select(entry => entry.Key).ToList())
                    _bonds.Remove(key);
            }

            _bonds[(botId, playerId)] = (bond, now);
        }
    }

    /// <summary>
    /// What the two did together last, null when they never met
    /// </summary>
    public BotBond? BondOf(uint botId, uint playerId)
    {
        lock (_lock)
            return _bonds.TryGetValue((botId, playerId), out var bond) ? bond.Bond : null;
    }

    /// <summary>
    /// Compares who is online now with who was before
    /// </summary>
    public List<(uint Player, BotPlayerNews News)> Look(IEnumerable<(uint Id, int Level)> online, DateTime now)
    {
        var news = new List<(uint, BotPlayerNews)>();
        lock (_lock)
        {
            foreach (var (id, level) in online)
            {
                if (_seen.TryGetValue(id, out var old))
                {
                    if (now - old.SeenAt >= s_awayFor)
                        news.Add((id, BotPlayerNews.CameBack));
                    else if (level > old.Level)
                        news.Add((id, BotPlayerNews.LeveledUp));
                }

                _seen[id] = (level, now);
            }
        }

        return news;
    }
}
