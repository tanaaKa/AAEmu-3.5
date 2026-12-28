using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// What kind of person a bot plays in chat
/// </summary>
public enum BotPersona
{
    /// <summary>Has seen it all and complains about most of it</summary>
    Veteran,

    /// <summary>Is new here and asks a lot</summary>
    Newbie,

    /// <summary>Thinks in gold</summary>
    Trader,

    /// <summary>Speaks as somebody who lives in this world</summary>
    Roleplayer,

    /// <summary>Takes nothing seriously</summary>
    Joker,

    /// <summary>Talks about fights and mostly about the ones it won</summary>
    Fighter,

    /// <summary>Is kind to everybody</summary>
    Helper,

    /// <summary>Says little and that in few words</summary>
    Quiet
}

/// <summary>
/// Which bot is which kind of person, and how much each kind talks
/// </summary>
public static class BotPersonas
{
    /// <summary>
    /// The kind of person a bot is. Decided by its name, so a bot stays the same person for good.
    /// </summary>
    public static BotPersona Of(string botName)
    {
        return Roll(botName, 61) switch
        {
            < 14 => BotPersona.Veteran,
            < 28 => BotPersona.Newbie,
            < 40 => BotPersona.Trader,
            < 48 => BotPersona.Roleplayer,
            < 64 => BotPersona.Joker,
            < 76 => BotPersona.Fighter,
            < 88 => BotPersona.Helper,
            _ => BotPersona.Quiet
        };
    }

    /// <summary>
    /// A number from 0 to 99 that is always the same for a name. Every salt gives another number.
    /// </summary>
    internal static int Roll(string botName, uint salt)
    {
        // Not string.GetHashCode, that one changes with every server start
        var hash = 2166136261u ^ salt * 16777619u;
        foreach (var c in botName ?? "")
            hash = unchecked((hash ^ char.ToLowerInvariant(c)) * 16777619u);

        // The last letters would otherwise hardly change the upper bits
        hash ^= hash >> 15;
        hash = unchecked(hash * 2246822519u);
        hash ^= hash >> 13;
        return (int)(hash % 100);
    }

    /// <summary>
    /// How readily a kind of person speaks up in a channel, compared with the others
    /// </summary>
    public static int TalkWeight(BotPersona? persona, ChatType type) => (persona, type) switch
    {
        (BotPersona.Trader, ChatType.Trade) => 45,
        (_, ChatType.Trade) => 10,
        (BotPersona.Fighter, ChatType.GroupFind) => 20,
        (null, _) => 10,
        (BotPersona.Newbie, _) => 14,
        (BotPersona.Joker, _) => 16,
        (BotPersona.Fighter or BotPersona.Helper, _) => 12,
        (BotPersona.Roleplayer, _) => 9,
        (BotPersona.Quiet, _) => 4,
        _ => 10
    };

    /// <summary>
    /// Picks one of a list, the talkative ones more often
    /// </summary>
    /// <returns>The place in the list, or -1 when it is empty</returns>
    public static int Pick(IReadOnlyList<BotPersona?> personas, ChatType type, Random random)
    {
        var total = personas.Sum(persona => TalkWeight(persona, type));
        if (total <= 0)
            return -1;

        var roll = random.Next(total);
        for (var i = 0; i < personas.Count; i++)
        {
            roll -= TalkWeight(personas[i], type);
            if (roll < 0)
                return i;
        }

        return personas.Count - 1;
    }
}
