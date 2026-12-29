namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// A conversation that is written out from start to end. Every turn starts with a letter for who says it, "A" is who
/// starts, and {a}, {b} and {c} are the names. The lines can hold slots, choices and shared words like all others.
/// </summary>
public record BotDialogue(params string[] Turns)
{
    /// <summary>How many bots it takes</summary>
    public int Voices { get; } = Turns.Max(turn => turn[0] - 'A') + 1;
}

/// <summary>Somebody who takes part in a conversation</summary>
/// <param name="Persona">Null when all bots are the same kind of person</param>
public readonly record struct BotChatVoice(string Name, BotPersona? Persona);

/// <summary>One line of a conversation</summary>
/// <param name="Voice">Who says it, 0 is who started</param>
/// <param name="At">Seconds after the first line</param>
public readonly record struct BotChatTurn(int Voice, string Text, double At);

/// <summary>
/// Works out who says what after somebody started a conversation. Sometimes there is one short answer, sometimes two
/// go back and forth or start to argue, and now and then somebody answers a minute late.
/// </summary>
public static class BotConversation
{
    /// <summary>How often a written conversation stops before its end, in percent</summary>
    private const int BreakOffPercent = 12;

    /// <summary>How often somebody throws a line in that has nothing to do with it, in percent</summary>
    private const int BystanderPercent = 10;

    /// <summary>How often somebody only reads it a minute later, in percent</summary>
    private const int LatePercent = 12;

    /// <summary>How often who started has the last word, in percent</summary>
    private const int ClosingPercent = 25;

    /// <summary>
    /// Seconds somebody needs to read and to type an answer
    /// </summary>
    public static double Pause(string text, Random random) => 2 + (text?.Length ?? 0) / 14.0 + random.NextDouble() * 6;

    /// <summary>
    /// What follows on the first line of a conversation
    /// </summary>
    /// <param name="voices">Who takes part, the first one is who started</param>
    /// <param name="slots">The values the first line was filled with, so that everyone talks about the same thing</param>
    /// <param name="firstAnswers">What the second voice picks its answer from, for one who was there when it happened</param>
    /// <param name="kept">The words the first line settled on, see <see cref="BotChatWords"/></param>
    public static List<BotChatTurn> Answer(BotChatThread thread, IReadOnlyList<BotChatVoice> voices, IReadOnlyDictionary<string, string> slots,
        Random random, BotChatMemory memory, IReadOnlyList<string> firstAnswers = null, Dictionary<string, string> kept = null)
    {
        var turns = new List<BotChatTurn>();
        if (voices.Count < 2)
            return turns;

        var values = new Dictionary<string, string>(slots, StringComparer.Ordinal);
        var said = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var at = 0.0;

        bool Say(int voice, int to, IReadOnlyList<string> lines, double wait = 0)
        {
            values["name"] = voices[to].Name;
            var text = BotChatLines.PickFresh(lines, values, random, memory, kept);
            if (text == null || !said.Add(text))
                return false;

            at += wait + Pause(text, random);
            turns.Add(new BotChatTurn(voice, text, at));
            return true;
        }

        bool Reply(int voice, int to, BotReaction reaction) =>
            Say(voice, to, BotPersonaLines.Reactions(voices[voice].Persona, reaction, random));

        if (!Say(1, 0, firstAnswers ?? thread.Answers))
            return turns;

        var hasThird = voices.Count > 2;
        var shape = random.Next(100);
        if (shape < 28)
        {
            // One answer is all there is
        }
        else if (shape < 54)
        {
            var more = random.Next(1, 4);
            for (var voice = 2; voice < voices.Count && more-- > 0; voice++)
                Say(voice, 0, thread.Answers);
        }
        else if (shape < 78 || !hasThird)
        {
            Reply(0, 1, BotReaction.Follow);
            Reply(1, 0, BotReaction.Comeback);
            if (hasThird && random.Next(100) < 45)
                Reply(2, 1, random.Next(3) == 0 ? BotReaction.Disagree : BotReaction.Agree);
        }
        else
        {
            Reply(2, 1, BotReaction.Disagree);
            Reply(1, 2, BotReaction.Comeback);
            if (random.Next(2) == 0)
                Reply(2, 1, BotReaction.Comeback);
            if (voices.Count > 3 && random.Next(100) < 40)
                Reply(3, random.Next(1, 3), BotReaction.Agree);
        }

        if (hasThird && random.Next(100) < BystanderPercent)
            Say(voices.Count - 1, 0, BotChatTopicLines.Bystander);
        if (turns[^1].Voice != 0 && random.Next(100) < ClosingPercent)
            Say(0, turns[^1].Voice, BotChatTopicLines.Closing);
        if (random.Next(100) < LatePercent)
            Say(voices.Count - 1, 0, BotPersonaLines.Late, 40 + random.Next(70));
        return turns;
    }

    /// <summary>
    /// Picks a written conversation there are enough voices and values for, one that was not held lately if there is any
    /// </summary>
    /// <param name="mayBreakOff">Whether it may stop early, which an offer somebody still has to take should not</param>
    /// <returns>All of its lines with the first one at 0 seconds, or null when none fits</returns>
    public static List<BotChatTurn> Play(IReadOnlyList<BotDialogue> dialogues, IReadOnlyList<BotChatVoice> voices,
        IReadOnlyDictionary<string, string> slots, Random random, BotChatMemory memory, bool mayBreakOff = true)
    {
        var values = new Dictionary<string, string>(slots, StringComparer.Ordinal);
        for (var i = 0; i < voices.Count; i++)
            values[((char)('a' + i)).ToString()] = voices[i].Name;

        List<BotChatTurn> used = null;
        foreach (var dialogue in BotChatLines.Shuffled(dialogues, random))
        {
            if (dialogue.Voices > voices.Count || (used != null && memory.WasUsed(dialogues, dialogue.Turns[0])))
                continue;

            var turns = Fill(dialogue, values, random);
            if (turns == null)
                continue;

            if (mayBreakOff && turns.Count > 3 && random.Next(100) < BreakOffPercent)
                turns.RemoveAt(turns.Count - 1);
            if (memory.WasUsed(dialogues, dialogue.Turns[0]))
            {
                used = turns;
                continue;
            }

            memory.Remember(dialogues, dialogue.Turns[0], dialogues.Count);
            return turns;
        }

        return used;
    }

    private static List<BotChatTurn> Fill(BotDialogue dialogue, IReadOnlyDictionary<string, string> values, Random random)
    {
        var kept = new Dictionary<string, string>(StringComparer.Ordinal);
        var turns = new List<BotChatTurn>();
        var at = 0.0;
        foreach (var turn in dialogue.Turns)
        {
            if (!BotChatLines.TryFill(BotChatLines.Expand(turn[2..], random, kept), values, out var text))
                return null;

            if (turns.Count > 0)
                at += Pause(text, random);
            turns.Add(new BotChatTurn(turn[0] - 'A', text, at));
        }

        return turns;
    }
}
