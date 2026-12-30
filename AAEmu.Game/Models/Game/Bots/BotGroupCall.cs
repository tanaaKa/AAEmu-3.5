using System.Text.RegularExpressions;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What a player wants to do with the group they call for</summary>
public enum BotGroupActivity
{
    /// <summary>The player did not say</summary>
    Any,
    Pvp,
    Rift,
    Boss,
    Dungeon,
    Packs,
    Hunt
}

/// <summary>A zone players can name in a call</summary>
/// <param name="IsInstance">Whether it is a dungeon that nobody can walk to</param>
public sealed record BotCallZone(uint GroupId, string Name, bool IsInstance);

/// <summary>What a player who calls for a group is after</summary>
/// <param name="Zone">Where the group goes, null when the player did not say</param>
/// <param name="Roles">Who is asked for, empty when everybody is welcome</param>
/// <param name="IsRaid">Whether more than a party is wanted</param>
/// <param name="Asked">How many are asked for, 0 when the player did not say</param>
/// <param name="IsOwn">Whether it is a call for others, not an answer to somebody else who calls</param>
public sealed record BotGroupCall(BotGroupActivity Activity, BotCallZone Zone, IReadOnlySet<BotRole> Roles, bool IsRaid, int Asked, bool IsOwn);

/// <summary>
/// Reads calls such as "lfm pvp in cinderstone", "forming pvp raid in cinderstone" or "need healer for hadir",
/// and decides who answers them
/// </summary>
public static partial class BotGroupCallRules
{
    private const int PartySize = 5;
    private const int RaidSize = 50;

    /// <summary>A part of the name of a zone is enough from this length on</summary>
    private const int ShortestPart = 5;

    private static readonly HashSet<string> s_openers = new(StringComparer.Ordinal) { "lfm", "lfp", "forming" };

    /// <summary>Words that make a call together with something to do or a place to go</summary>
    private static readonly HashSet<string> s_hints = new(StringComparer.Ordinal)
    {
        "lf", "raid", "group", "party", "team", "need", "looking", "anyone", "anybody", "who", "whos", "wanna", "want", "gathering", "starting", "making",
        "recruiting", "more", "people", "players", "join"
    };

    /// <summary>With these behind it "lf" or "looking for" calls for people whatever they are for</summary>
    private static readonly HashSet<string> s_people = new(StringComparer.Ordinal) { "more", "people", "players", "members", "group", "party", "raid" };

    /// <summary>Words of somebody who answers a call</summary>
    private static readonly HashSet<string> s_answers = new(StringComparer.Ordinal) { "inv", "invite", "me", "i", "im", "ill", "omw", "coming" };

    /// <summary>Words of a line that is about something else</summary>
    private static readonly HashSet<string> s_others = new(StringComparer.Ordinal)
    {
        "wts", "wtb", "wtt", "selling", "buying", "guild", "guilds", "expedition", "family", "where", "what", "how", "why", "when", "which", "know", "won",
        "was", "were", "did", "does", "bot", "bots"
    };

    private static readonly HashSet<string> s_raid = new(StringComparer.Ordinal) { "raid", "raids", "zerg" };

    private static readonly (BotGroupActivity Activity, HashSet<string> Words)[] s_activities =
    [
        (BotGroupActivity.Pvp, new(StringComparer.Ordinal) { "pvp", "wpvp", "gank", "ganking", "pk", "war", "honor", "honour", "reds", "battle" }),
        (BotGroupActivity.Rift, new(StringComparer.Ordinal) { "rift", "rifts", "crimson", "grimghast", "cr", "gr" }),
        (BotGroupActivity.Boss, new(StringComparer.Ordinal) { "boss", "bosses", "kraken", "worldboss" }),
        (BotGroupActivity.Dungeon, new(StringComparer.Ordinal) { "dungeon", "dungeons", "instance", "library" }),
        (BotGroupActivity.Packs, new(StringComparer.Ordinal) { "pack", "packs", "traderun", "traderuns" }),
        (BotGroupActivity.Hunt, new(StringComparer.Ordinal) { "grind", "grinding", "quest", "quests", "questing", "farm", "farming", "exp", "xp", "mobs", "leveling" })
    ];

    /// <summary>Words in the names of zones that people also use for other things. Only the full name counts for those.</summary>
    private static readonly HashSet<string> s_common = new(StringComparer.Ordinal)
    {
        "ancient", "archives", "arena", "basin", "battle", "boiling", "bookroom", "broken", "camp", "castle", "cellar", "chamber", "corner", "cradle", "crowns",
        "decisive", "deranged", "dream", "drill", "drowned", "encyclopedia", "evening", "farm", "fields", "forbidden", "forest", "free", "frozen", "garden", "golden",
        "greater", "gulf", "hall", "harbor", "headlands", "heart", "hills", "island", "isle", "lesser", "lost", "love", "meadow", "mines", "moor", "mountains",
        "path", "peninsula", "plains", "queen", "queens", "reading", "ridgelands", "rock", "room", "ruins", "savannah", "screaming", "screening", "shattered", "shore",
        "shores", "silent", "sound", "strait", "straits", "study", "summit", "swirling", "tundra", "white", "wilds"
    };

    [GeneratedRegex(@"\blf\s?(\d{1,2})\s?m\b|\bneed\s+(\d{1,2})\b(?!\s*(?:g|k|min|mins|minutes|silver|gold)\b)")]
    private static partial Regex AskedPattern();

    [GeneratedRegex("[a-z0-9]+")]
    private static partial Regex WordPattern();

    private static List<string> Split(string text) => WordPattern().Matches(text.ToLowerInvariant().Replace("'", "")).Select(match => match.Value).ToList();

    /// <summary>
    /// Reads a line of a player as a call for a group
    /// </summary>
    /// <param name="isGroupChannel">Whether it was said in the channel for groups, where fewer words are enough</param>
    /// <param name="zones">The zones a player can name</param>
    /// <returns>Null when the line is about something else</returns>
    public static BotGroupCall Read(string message, bool isGroupChannel, IReadOnlyList<BotCallZone> zones)
    {
        if (string.IsNullOrWhiteSpace(message))
            return null;

        var words = Split(message);
        var known = words.ToHashSet(StringComparer.Ordinal);
        if (known.Overlaps(s_others))
            return null;

        var zone = FindZone(words, zones);
        var activity = s_activities.FirstOrDefault(entry => known.Overlaps(entry.Words)).Activity;
        // The name of a dungeon can hold a word such as farm
        if (activity is BotGroupActivity.Any or BotGroupActivity.Hunt && zone is { IsInstance: true })
            activity = BotGroupActivity.Dungeon;

        var asked = 0;
        var isCounted = false;
        if (AskedPattern().Match(message.ToLowerInvariant()) is { Success: true } match)
        {
            isCounted = match.Groups[1].Success;
            asked = int.Parse(isCounted ? match.Groups[1].Value : match.Groups[2].Value);
        }

        var hasGoal = activity != BotGroupActivity.Any || zone != null;
        var roles = RolesIn(known);
        var isLooking = known.Contains("lf") || (known.Contains("looking") && known.Contains("for"));
        var isOpen = isCounted || known.Overlaps(s_openers) || (isLooking && (hasGoal || roles.Count > 0 || known.Overlaps(s_people)));
        var isHint = isGroupChannel && known.Overlaps(s_hints) && (hasGoal || (roles.Count > 0 && known.Contains("need")));
        var isAlone = known.Contains("lfg");
        if (!isOpen && !isHint && !isAlone)
            return null;

        // Somebody without a group names the role they have themselves
        var isOwn = isOpen || (isHint && !isAlone && !known.Overlaps(s_answers));
        return new BotGroupCall(activity, zone, isOwn ? roles : new HashSet<BotRole>(), known.Overlaps(s_raid), asked, isOwn);
    }

    private static HashSet<BotRole> RolesIn(HashSet<string> words)
    {
        var roles = new HashSet<BotRole>();
        if (words.Overlaps(["healer", "healers", "heal", "heals"]))
            roles.Add(BotRole.Healer);
        if (words.Overlaps(["tank", "tanks"]))
            roles.Add(BotRole.Tank);
        if (words.Overlaps(["dps", "dd", "damage"]))
            roles.Add(BotRole.Damage);
        return roles;
    }

    /// <summary>
    /// The zone that is named in a line, by its full name or by a part nobody uses for anything else
    /// </summary>
    /// <returns>Null when none is</returns>
    public static BotCallZone FindZone(IReadOnlyList<string> words, IReadOnlyList<BotCallZone> zones)
    {
        BotCallZone best = null;
        var bestScore = 0;
        foreach (var zone in zones)
        {
            var name = Split(zone.Name).Where(word => word is not ("the" or "of" or "s")).ToList();
            var score = Score(words, name);
            // A dungeon comes in two sizes, and the plain one has the shorter name
            if (score > bestScore || (score == bestScore && score > 0 && zone.Name.Length < best.Name.Length))
            {
                best = zone;
                bestScore = score;
            }
        }

        return best;
    }

    private static int Score(IReadOnlyList<string> words, List<string> name)
    {
        if (name.Count == 0)
            return 0;

        for (var at = 0; at + name.Count <= words.Count; at++)
        {
            if (name.Count == 1 && s_common.Contains(name[0]))
                break;
            if (words.Skip(at).Take(name.Count).SequenceEqual(name))
                return 1000 + name.Sum(word => word.Length);
        }

        var score = 0;
        foreach (var word in words.Where(word => word.Length >= ShortestPart))
        {
            if (name.Exists(part => !s_common.Contains(part) && part.StartsWith(word, StringComparison.Ordinal)))
                score = Math.Max(score, word.Length);
        }

        return score;
    }

    /// <summary>
    /// How many bots answer a call
    /// </summary>
    /// <param name="members">How many are in the group of the player, 0 without one</param>
    /// <param name="isTeamRaid">The group is a raid already</param>
    /// <param name="most">No more than this many answer one call</param>
    public static int Wanted(BotGroupCall call, int members, bool isTeamRaid, int most)
    {
        var room = (isTeamRaid || call.IsRaid ? RaidSize : PartySize) - Math.Max(1, members);
        if (call.Asked > 0)
            room = Math.Min(room, call.Asked);
        return Math.Clamp(room, 0, Math.Max(0, most));
    }

    /// <summary>
    /// Picks who answers. A healer and a tank come first when the group has none, then whoever is closest in level and in distance.
    /// </summary>
    /// <param name="playerLevel">Level of the player who calls</param>
    /// <param name="wanted">The roles the player asks for, empty for all</param>
    /// <param name="there">The roles that are in the group already</param>
    /// <returns>Places in the list of candidates</returns>
    public static List<int> Pick(IReadOnlyList<(BotRole Role, int Level, float Distance)> candidates, int playerLevel, IReadOnlySet<BotRole> wanted,
        IReadOnlySet<BotRole> there, int count)
    {
        var order = Enumerable.Range(0, candidates.Count)
            .Where(index => wanted.Count == 0 || wanted.Contains(candidates[index].Role))
            .OrderBy(index => Math.Abs(candidates[index].Level - playerLevel)).ThenBy(index => candidates[index].Distance).ToList();

        var picked = new List<int>();
        foreach (var role in new[] { BotRole.Healer, BotRole.Tank })
        {
            if (there.Contains(role) || picked.Count >= count)
                continue;
            var first = order.FindIndex(index => candidates[index].Role == role);
            if (first < 0)
                continue;
            picked.Add(order[first]);
            order.RemoveAt(first);
        }

        picked.AddRange(order.Take(Math.Max(0, count - picked.Count)));
        return picked;
    }

    /// <summary>
    /// Whether a bot that was just invited goes to the zone the player named and waits there. Close to the player or once the
    /// player is there it goes with them.
    /// </summary>
    public static bool GoesAhead(uint callZone, uint playerZone, float distance, float nearRadius)
    {
        return callZone != 0 && callZone != playerZone && distance > nearRadius;
    }
}
