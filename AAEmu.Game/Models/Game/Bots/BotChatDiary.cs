namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Something a bot went through and may tell others about
/// </summary>
public enum BotStory
{
    Died,
    LevelUp,
    PlayerKilled,
    KilledByPlayer,
    BossDown,
    DungeonCleared,
    PackSold,
    Crafted,
    GearFound,
    GearBought,
    PetGot,
    HouseBuilt,
    GoalReached,
    DuelWon,
    DuelLost
}

/// <summary>A story with what it takes to tell it</summary>
/// <param name="Facts">The values its lines can mention</param>
/// <param name="Witnesses">Names of the bots that were there</param>
public record BotStoryEntry(BotStory Kind, DateTime At, IReadOnlyDictionary<string, string> Facts, IReadOnlyList<string> Witnesses);

/// <summary>
/// What a bot went through lately and has not told anyone. Only the last few things are kept and nobody talks about
/// them an hour later.
/// </summary>
public class BotChatDiary
{
    private const int MaxEntries = 4;

    /// <summary>How long something is worth telling</summary>
    public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(40);

    private readonly List<BotStoryEntry> _entries = [];
    private readonly Lock _lock = new();

    public void Note(BotStoryEntry entry)
    {
        lock (_lock)
        {
            // Only the last one of a kind, nobody lists all deaths of an evening
            _entries.RemoveAll(other => other.Kind == entry.Kind);
            _entries.Add(entry);
            if (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
        }
    }

    /// <param name="mayTell">Which kinds may be told at the moment, all of them when it is left out</param>
    public bool HasStory(DateTime now, Func<BotStory, bool> mayTell = null)
    {
        lock (_lock)
            return _entries.Exists(entry => now - entry.At < Fresh && mayTell?.Invoke(entry.Kind) != false);
    }

    /// <summary>
    /// Takes one of the stories out to tell it. It does not come up again.
    /// </summary>
    /// <returns>Null when there is nothing to tell</returns>
    public BotStoryEntry Take(DateTime now, Random random, Func<BotStory, bool> mayTell = null)
    {
        lock (_lock)
        {
            _entries.RemoveAll(entry => now - entry.At >= Fresh);
            var usable = _entries.Where(entry => mayTell?.Invoke(entry.Kind) != false).ToList();
            if (usable.Count == 0)
                return null;

            var story = usable[random.Next(usable.Count)];
            _entries.Remove(story);
            return story;
        }
    }

    /// <summary>
    /// What happened lately, for others to talk about. It stays in the diary.
    /// </summary>
    public List<BotStoryEntry> Recent(DateTime now)
    {
        lock (_lock)
            return _entries.Where(entry => now - entry.At < Fresh).ToList();
    }

    public void Clear()
    {
        lock (_lock)
            _entries.Clear();
    }

    /// <summary>
    /// How somebody says when it was
    /// </summary>
    public static string Ago(TimeSpan time) => time.TotalMinutes switch
    {
        < 4 => "just now",
        < 12 => "a few minutes ago",
        < 25 => "a while ago",
        _ => "earlier"
    };
}
