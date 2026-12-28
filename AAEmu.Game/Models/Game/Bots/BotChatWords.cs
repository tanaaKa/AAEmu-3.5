namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Words that stand in for each other, so that one line turns into many. A line asks for one with a name in angle
/// brackets, such as "that was &lt;bad&gt;". With a number behind the name the whole conversation keeps the word,
/// so everybody talks about the same &lt;goods1&gt;.
/// </summary>
public static class BotChatWords
{
    public static readonly IReadOnlyDictionary<string, string[]> Pools = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["laugh"] = ["lol", "haha", "lmao", "heh", "hah", "ha"],
        ["yes"] = ["yes", "yep", "yeah", "yup", "sure", "pretty much", "correct", "indeed"],
        ["no"] = ["no", "nope", "nah", "no way", "not really", "absolutely not", "never"],
        ["very"] = ["really", "so", "weirdly", "stupidly", "extremely", "kind of", "surprisingly"],
        ["good"] = ["good", "great", "solid", "amazing", "decent", "unreal", "pretty nice", "fantastic", "rather nice"],
        ["bad"] = ["bad", "awful", "rough", "terrible", "painful", "cursed", "miserable", "embarrassing", "grim"],
        ["wow"] = ["wow", "ok wow", "huh", "dang", "oof", "whoa", "no way", "oh"],
        ["think"] = ["i think", "pretty sure", "i guess", "if you ask me", "honestly", "from what i saw", "as far as i know"],
        ["thanks"] = ["thanks", "thx", "ty", "cheers", "much appreciated", "thank you"],
        ["food"] = ["pizza", "noodles", "soup", "tacos", "fries", "a sandwich", "dumplings", "pancakes", "leftover curry", "cereal", "toast", "ice cream"],
        ["drink"] = ["coffee", "tea", "hot chocolate", "soda", "orange juice", "an energy drink", "water"],
        ["pet"] = ["cat", "dog", "hamster", "parrot", "rabbit", "ferret"],
        ["relative"] = ["mom", "brother", "sister", "roommate", "uncle", "grandma", "cousin", "neighbor", "coworker"],
        ["chore"] = ["the dishes", "the laundry", "my homework", "the vacuuming", "the taxes", "the groceries", "the trash"],
        ["while"] = ["five minutes", "ten minutes", "an hour", "half the evening", "three days", "way too long"],
        ["when"] = ["today", "earlier", "last night", "this morning", "yesterday", "on the weekend"],
        ["many"] = ["two", "three", "four", "five", "nine", "twelve", "about forty", "way too many"],
        ["mount"] = ["donkey", "horse", "pony", "mule", "leomorph"],
        ["place"] = ["the auction house", "the farm", "the docks", "the warehouse", "the workbench", "town", "the vendor", "the mailbox"],
        ["goods"] = ["lumber", "fabric", "leather", "iron ingots", "stone bricks", "barley", "milk", "eggs", "potatoes", "wheat", "wool", "honey"],
        ["gear"] = ["helmet", "belt", "cloak", "ring", "necklace", "shield", "chestpiece", "hat", "bow", "dagger"],
        ["critter"] = ["goblin", "bear", "spider", "boar", "crab", "bat", "scarecrow", "seagull", "goat", "lizard", "chicken"],
        ["job"] = ["farming", "fishing", "trade packs", "crafting", "mining", "logging", "questing", "cooking"],
        ["plan"] = ["a nap", "a snack", "a second farm", "a bigger boat", "early retirement", "one more quest", "a haircut", "a better plan"],
        ["feeling"] = ["tired", "lost", "poor", "fine", "hungry", "confused", "unstoppable", "sleepy", "lucky"],
        ["thing"] = ["glider", "farm", "boat", "backpack", "map", "hat", "scarecrow", "fishing rod", "keyboard"],
        ["direction"] = ["left", "right", "north", "south", "up the hill", "down the road", "past the bridge", "behind the inn"]
    };

    /// <summary>
    /// Puts words in for the names in a line
    /// </summary>
    /// <param name="kept">The words a conversation settled on, null when nothing has to be kept</param>
    public static string Fill(string line, Random random, Dictionary<string, string> kept = null)
    {
        var start = line.IndexOf('<');
        while (start >= 0)
        {
            var end = line.IndexOf('>', start);
            if (end < 0)
                return line;

            var key = line[(start + 1)..end];
            var word = WordFor(key, random, kept);
            if (word == null)
            {
                // Something else, such as a heart
                start = line.IndexOf('<', start + 1);
                continue;
            }

            line = line[..start] + word + line[(end + 1)..];
            start = line.IndexOf('<', start + word.Length);
        }

        return line;
    }

    private static string WordFor(string key, Random random, Dictionary<string, string> kept)
    {
        if (kept != null && kept.TryGetValue(key, out var known))
            return known;

        var isKept = key.Length > 0 && char.IsAsciiDigit(key[^1]);
        if (!Pools.TryGetValue(isKept ? key[..^1] : key, out var pool))
            return null;

        var word = pool[random.Next(pool.Length)];
        if (isKept && kept != null)
        {
            // Two words of one kind in a conversation are two different ones
            var taken = kept.Where(other => other.Key[..^1] == key[..^1]).Select(other => other.Value).ToHashSet();
            for (var i = 0; i < 8 && taken.Contains(word); i++)
                word = pool[random.Next(pool.Length)];
            kept[key] = word;
        }

        return word;
    }
}
