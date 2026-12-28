using System.Text;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// How a bot handles its keyboard: some hit the wrong keys and correct themselves, some shorten words, some send one
/// sentence in two messages. Decided by the name, so a sloppy typist stays one.
/// </summary>
public static class BotChatTyping
{
    private static readonly (string Long, string Short)[] s_short =
    [
        ("right now", "rn"), ("dont know", "dunno"), ("going to", "gonna"), ("want to", "wanna"), ("got to", "gotta"), ("because", "bc"),
        ("people", "ppl"), ("please", "pls"), ("really", "rly"), ("probably", "prob"), ("tomorrow", "tmr"), ("though", "tho"),
        ("thanks", "thx"), ("you", "u"), ("your", "ur"), ("are", "r"), ("between", "btwn"), ("with", "w/"), ("someone", "some1"), ("and", "n")
    ];

    private const string Keys = "qwertyuiop asdfghjkl zxcvbnm";

    /// <summary>How often in a hundred lines a bot hits a wrong key</summary>
    public static int TypoPercent(string botName) => BotPersonas.Roll(botName, 7) switch
    {
        < 40 => 1,
        < 75 => 5,
        < 92 => 11,
        _ => 20
    };

    public static bool Shortens(string botName) => BotPersonas.Roll(botName, 11) < 28;
    public static bool Trails(string botName) => BotPersonas.Roll(botName, 13) < 16;
    public static bool Splits(string botName) => BotPersonas.Roll(botName, 17) < 30;

    /// <summary>
    /// Types a finished line
    /// </summary>
    /// <returns>The messages to send one after the other, always at least one</returns>
    public static List<string> Type(string text, string botName, Random random)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length < 6)
            return [text];

        var isCareful = BotChatLines.StyleOf(botName) == BotChatStyle.Proper;
        if (!isCareful && Shortens(botName) && random.Next(100) < 55)
            text = Shorten(text);
        if (!isCareful && Trails(botName) && char.IsLetterOrDigit(text[^1]) && random.Next(100) < 45)
            text += random.Next(3) == 0 ? ".." : "...";

        List<string> messages = [text];
        if (Splits(botName) && random.Next(100) < 45)
            messages = Split(text);

        if (random.Next(100) >= (isCareful ? TypoPercent(botName) / 3 : TypoPercent(botName)))
            return messages;

        var typed = Mistype(messages[^1], random, out var meant);
        if (meant == null)
            return messages;

        messages[^1] = typed;
        if (random.Next(100) < 45)
            messages.Add("*" + meant);
        return messages;
    }

    /// <summary>
    /// Writes whole words the short way
    /// </summary>
    public static string Shorten(string text)
    {
        foreach (var (full, brief) in s_short)
        {
            var start = text.IndexOf(full, StringComparison.Ordinal);
            while (start >= 0)
            {
                var end = start + full.Length;
                var isWord = (start == 0 || !char.IsLetterOrDigit(text[start - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]) && text[end] != '\'');
                if (isWord)
                    text = text[..start] + brief + text[end..];
                start = text.IndexOf(full, start + (isWord ? brief.Length : full.Length), StringComparison.Ordinal);
            }
        }

        return text;
    }

    /// <summary>
    /// Breaks a line in two behind a comma or a full stop near its middle
    /// </summary>
    public static List<string> Split(string text)
    {
        var best = -1;
        for (var i = 8; i < text.Length - 6; i++)
        {
            if (text[i] is ',' or '.' or '!' or '?' && text[i + 1] == ' ' && (best < 0 || Math.Abs(i - text.Length / 2) < Math.Abs(best - text.Length / 2)))
                best = i;
        }

        if (best < 0)
            return [text];
        return [text[..(text[best] == ',' ? best : best + 1)].TrimEnd(), text[(best + 2)..].TrimStart()];
    }

    /// <summary>
    /// Hits a wrong key in one ordinary word. Names stay as they are, somebody may have to look for them.
    /// </summary>
    /// <param name="meant">The word as it should have been, null when no word was long enough</param>
    public static string Mistype(string text, Random random, out string meant)
    {
        meant = null;
        var words = text.Split(' ');
        var places = Enumerable.Range(0, words.Length).Where(i => words[i].Length is >= 4 and <= 12 && words[i].All(char.IsAsciiLetterLower)).ToList();
        if (places.Count == 0)
            return text;

        var place = places[random.Next(places.Count)];
        var word = new StringBuilder(words[place]);
        var at = random.Next(1, word.Length - 1);
        switch (random.Next(4))
        {
            case 0:
                (word[at], word[at + 1]) = (word[at + 1], word[at]);
                break;
            case 1:
                word.Remove(at, 1);
                break;
            case 2:
                word.Insert(at, word[at]);
                break;
            default:
                var key = Keys.IndexOf(word[at]);
                word[at] = key + 1 < Keys.Length && Keys[key + 1] != ' ' ? Keys[key + 1] : Keys[key - 1];
                break;
        }

        // Two equal letters that change places are no mistake
        if (word.ToString() == words[place])
            return text;

        meant = words[place];
        words[place] = word.ToString();
        return string.Join(' ', words);
    }
}
