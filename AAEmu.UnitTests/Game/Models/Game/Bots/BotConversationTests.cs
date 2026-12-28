using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Chat;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotConversationTests
{
    /// <summary>What a bot always knows about itself</summary>
    private static Dictionary<string, string> Slots(params string[] more)
    {
        var slots = new Dictionary<string, string>
        {
            ["level"] = "31", ["day"] = "friday", ["zone"] = "Solzreed Peninsula", ["class"] = "Darkrunner", ["mob"] = "Lilyut Crested Lizard",
            ["item"] = "Iron Ore", ["price"] = "2g", ["less"] = "1g"
        };
        foreach (var key in more)
            slots[key] = "Something";
        return slots;
    }

    private static readonly BotChatVoice[] s_voices =
        [new("Mirabel", BotPersona.Newbie), new("Bren", BotPersona.Veteran), new("Alia", BotPersona.Joker), new("Tomas", BotPersona.Quiet)];

    private static bool IsClean(string text) =>
        !string.IsNullOrWhiteSpace(text) && text.Trim() == text && !text.Contains("  ") && text.Length <= 150
        && text.All(c => c is >= ' ' and <= '~') && text.IndexOfAny(['[', ']', '|', '{', '}']) < 0
        && !(text.Contains('<') && text.Contains('>'))
        && !System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(a|an|the) (a|an|the)\b");

    /// <summary>Tries a line with many choices of words</summary>
    private static async Task CheckLine(string line, Dictionary<string, string> slots)
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var isFilled = BotChatLines.TryFill(BotChatLines.Expand(line, new Random(seed)), slots, out var text);
            await Assert.That(isFilled && IsClean(text)).IsTrue().Because($"\"{line}\" became \"{text}\"");
        }
    }

    [Test]
    public async Task Dialogues_EveryOne_CanBeHeldAndStartsWithItsFirstVoice()
    {
        foreach (var type in new[] { ChatType.Ally, ChatType.Shout, ChatType.Trade, ChatType.GroupFind, ChatType.Party, ChatType.Clan, ChatType.Family, ChatType.White })
        {
            var table = BotDialogueLines.For(type);
            await Assert.That(table.Select(dialogue => dialogue.Turns[0]).Distinct().Count()).IsEqualTo(table.Count);

            // Only guild lines know a guild and only what is said nearby knows who stands there
            var slots = type == ChatType.Clan ? Slots("guild") : type == ChatType.White ? Slots("npc", "hour") : Slots();
            foreach (var dialogue in table)
            {
                await Assert.That(dialogue.Turns[0]).StartsWith("A ");
                await Assert.That(dialogue.Voices).IsBetween(1, 3);
                await Assert.That(dialogue.Turns.All(turn => turn[1] == ' ')).IsTrue();
                for (var seed = 0; seed < 8; seed++)
                {
                    var turns = BotConversation.Play([dialogue], s_voices, slots, new Random(seed), new BotChatMemory(), false);
                    await Assert.That(turns).IsNotNull().Because(dialogue.Turns[0]);
                    await Assert.That(turns.All(turn => IsClean(turn.Text))).IsTrue().Because(string.Join(" / ", turns.Select(turn => turn.Text)));
                    await Assert.That(turns.Count).IsEqualTo(dialogue.Turns.Length);
                }
            }
        }
    }

    [Test]
    public async Task Offers_EveryOne_IsSettledWithinTheConversation()
    {
        // Nobody should run after an offer that was never real
        foreach (var dialogue in BotDialogueLines.Trade.Where(dialogue => dialogue.Turns[0].StartsWith("A wt") || dialogue.Turns[0].StartsWith("A selling")))
            await Assert.That(dialogue.Voices).IsGreaterThan(1);
    }

    [Test]
    public async Task Play_NotEnoughVoices_PicksOneThatFits()
    {
        BotDialogue[] table = [new("A hi", "B hi", "C hi"), new("A hello {b}", "B hello {a}")];

        for (var seed = 0; seed < 20; seed++)
        {
            var turns = BotConversation.Play(table, s_voices[..2], Slots(), new Random(seed), new BotChatMemory());
            await Assert.That(turns.Select(turn => turn.Text).SequenceEqual(["hello Bren", "hello Mirabel"])).IsTrue();
        }

        await Assert.That(BotConversation.Play(table, s_voices[..1], Slots(), new Random(1), new BotChatMemory())).IsNull();
    }

    [Test]
    public async Task Play_ManyTimes_ComesBackOnlyAfterHalfOfTheTable()
    {
        var table = Enumerable.Range(0, 10).Select(i => new BotDialogue($"A number {i}", "B ok")).ToArray();
        var memory = new BotChatMemory();
        var random = new Random(3);
        var said = Enumerable.Range(0, 100).Select(_ => BotConversation.Play(table, s_voices, Slots(), random, memory)[0].Text).ToList();

        for (var i = 0; i < said.Count; i++)
            await Assert.That(said.Skip(i + 1).Take(5).Contains(said[i])).IsFalse();
    }

    [Test]
    public async Task Answer_ManyConversations_HaveDifferentShapes()
    {
        var random = new Random(9);
        var memory = new BotChatMemory();
        var lengths = new HashSet<int>();
        var comesBack = 0;
        for (var i = 0; i < 400; i++)
        {
            var thread = BotChatLines.World[i % BotChatLines.World.Count];
            var turns = BotConversation.Answer(thread, s_voices, Slots(), random, memory);
            lengths.Add(turns.Count);
            if (turns.Exists(turn => turn.Voice == 0))
                comesBack++;

            await Assert.That(turns.All(turn => IsClean(turn.Text))).IsTrue().Because(string.Join(" / ", turns.Select(turn => turn.Text)));
            await Assert.That(turns.Select(turn => turn.Text.ToLowerInvariant()).Distinct().Count()).IsEqualTo(turns.Count);
            for (var k = 1; k < turns.Count; k++)
                await Assert.That(turns[k].At).IsGreaterThan(turns[k - 1].At);
        }

        await Assert.That(lengths.Count).IsGreaterThanOrEqualTo(4);
        await Assert.That(comesBack).IsBetween(80, 280);
    }

    [Test]
    public async Task Answer_NobodyElseThere_StaysEmpty()
    {
        await Assert.That(BotConversation.Answer(new BotChatThread("hi", "hey"), s_voices[..1], Slots(), new Random(1), new BotChatMemory()).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Answer_SomebodySawIt_AnswersFirst()
    {
        var turns = BotConversation.Answer(new BotChatThread("it was big", "no"), s_voices, Slots(), new Random(1), new BotChatMemory(), ["i was there {name}"]);

        await Assert.That(turns[0]).IsEqualTo(new BotChatTurn(1, "i was there Mirabel", turns[0].At));
    }

    [Test]
    public async Task Personas_EveryKind_HasLinesThatCanAlwaysBeSaid()
    {
        foreach (var persona in Enum.GetValues<BotPersona>())
        {
            var talk = BotPersonaLines.All[persona];
            await Assert.That(talk.Openers.Select(thread => thread.Opener).Distinct().Count()).IsEqualTo(talk.Openers.Count);
            foreach (var line in talk.Openers.Select(thread => thread.Opener).Concat(talk.Mutter))
                await CheckLine(line, Slots());
            foreach (var line in talk.Openers.SelectMany(thread => thread.Answers).Concat(talk.Reactions.Values.SelectMany(lines => lines)).Concat(talk.Greet).Concat(talk.Question))
                await CheckLine(line, Slots("name"));
            await Assert.That(talk.Reactions.Count).IsEqualTo(Enum.GetValues<BotReaction>().Length);
        }

        foreach (var line in BotPersonaLines.Common.Values.SelectMany(lines => lines).Concat(BotPersonaLines.Late))
            await CheckLine(line, Slots("name"));
        foreach (var line in BotPersonaLines.NobodyAnswered)
            await CheckLine(line, Slots());
    }

    [Test]
    public async Task Stories_EveryKind_CanBeToldWithWhatIsKnown()
    {
        var known = new Dictionary<BotStory, string[]>
        {
            [BotStory.Died] = ["foe", "where", "ago"], [BotStory.PlayerKilled] = ["foe", "where", "ago"], [BotStory.KilledByPlayer] = ["foe", "where", "ago"],
            [BotStory.DuelWon] = ["foe", "where", "ago"], [BotStory.DuelLost] = ["foe", "where", "ago"], [BotStory.PackSold] = ["where", "ago"],
            [BotStory.HouseBuilt] = ["where", "ago"], [BotStory.GearBought] = ["what", "where", "ago"]
        };
        foreach (var kind in Enum.GetValues<BotStory>())
        {
            var slots = Slots(known.GetValueOrDefault(kind, ["what", "where", "ago"]));
            foreach (var thread in BotStoryLines.Told[kind])
                await CheckLine(thread.Opener, slots);
            slots["name"] = "Mirabel";
            foreach (var answer in BotStoryLines.Told[kind].SelectMany(thread => thread.Answers))
                await CheckLine(answer, slots);
        }

        foreach (var line in BotStoryLines.Witness.Concat(BotStoryLines.Greet.Values.SelectMany(lines => lines)).Concat(BotStoryLines.WelcomeBack))
            await CheckLine(line, new Dictionary<string, string> { ["name"] = "Mirabel" });
        foreach (var line in BotStoryLines.Congratulate)
            await CheckLine(line, new Dictionary<string, string> { ["name"] = "Mirabel", ["newlevel"] = "12" });
        await Assert.That(BotStoryLines.Greet.Count).IsEqualTo(Enum.GetValues<BotBond>().Length);
    }

    [Test]
    public async Task PartyMoments_EveryOne_HasLines()
    {
        foreach (var moment in Enum.GetValues<BotPartyMoment>())
        {
            var hasName = moment is BotPartyMoment.MemberDown or BotPartyMoment.PatientLow;
            foreach (var line in BotPartyTalk.Lines[moment])
                await CheckLine(line, hasName ? new Dictionary<string, string> { ["name"] = "Mirabel" } : []);
        }

        foreach (var line in BotDialogueLines.Adverts)
            await CheckLine(line, new Dictionary<string, string> { ["item"] = "Iron Ore", ["price"] = "2g", ["day"] = "friday" });
        foreach (var line in BotDialogueLines.Surroundings)
            await CheckLine(line, Slots("npc", "hour"));
    }

    [Test]
    public async Task Persona_ManyNames_AreSpreadAndStayTheSame()
    {
        var all = Enumerable.Range(0, 2000).Select(i => BotPersonas.Of($"Name{i}")).ToList();

        await Assert.That(BotPersonas.Of("Mirabel")).IsEqualTo(BotPersonas.Of("mirabel"));
        foreach (var persona in Enum.GetValues<BotPersona>())
            await Assert.That(all.Count(one => one == persona)).IsBetween(80, 420);
    }

    [Test]
    public async Task Pick_TradeChat_IsMostlyUsedByTraders()
    {
        var random = new Random(5);
        BotPersona?[] personas = [BotPersona.Trader, BotPersona.Joker, null];
        var picks = Enumerable.Range(0, 1000).Select(_ => BotPersonas.Pick(personas, ChatType.Trade, random)).ToList();

        await Assert.That(picks.Count(pick => pick == 0)).IsGreaterThan(550);
        await Assert.That(picks.Distinct().Count()).IsEqualTo(3);
        await Assert.That(BotPersonas.Pick([], ChatType.Trade, random)).IsEqualTo(-1);
    }

    [Test]
    public async Task Fill_NumberedWord_StaysTheSameInAConversation()
    {
        for (var seed = 0; seed < 30; seed++)
        {
            var random = new Random(seed);
            var kept = new Dictionary<string, string>();
            var first = BotChatWords.Fill("<food1> <food2>", random, kept);

            await Assert.That(BotChatWords.Fill("<food1> <food2>", random, kept)).IsEqualTo(first);
            await Assert.That(kept["food1"]).IsNotEqualTo(kept["food2"]);
        }

        await Assert.That(BotChatWords.Fill("i <3 you <unknown>", new Random(1))).IsEqualTo("i <3 you <unknown>");
    }

    [Test]
    public async Task Split_LineWithComma_BecomesTwoMessages()
    {
        await Assert.That(BotChatTyping.Split("i was there, it was not pretty").SequenceEqual(["i was there", "it was not pretty"])).IsTrue();
        await Assert.That(BotChatTyping.Split("i was there. it was not pretty").SequenceEqual(["i was there.", "it was not pretty"])).IsTrue();
        await Assert.That(BotChatTyping.Split("no pause in here at all").Count).IsEqualTo(1);
        await Assert.That(BotChatTyping.Split("it costs 1,000,000 in there").Count).IsEqualTo(1);
    }

    [Test]
    public async Task Mistype_AnyLine_ChangesOneOrdinaryWord()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            const string Line = "the Gray Wolf near Marianople took my lunch again";
            var typed = BotChatTyping.Mistype(Line, new Random(seed), out var meant).Split(' ');
            var words = Line.Split(' ');
            var changed = Enumerable.Range(0, words.Length).Where(i => typed[i] != words[i]).ToList();

            await Assert.That(changed.Count).IsEqualTo(meant == null ? 0 : 1);
            if (meant != null)
                await Assert.That(meant is "near" or "took" or "lunch" or "again").IsTrue();
        }
    }

    [Test]
    public async Task Shorten_WordInsideAnother_IsLeftAlone()
    {
        await Assert.That(BotChatTyping.Shorten("are you sure your area is sandy")).IsEqualTo("r u sure ur area is sandy");
    }

    [Test]
    public async Task Type_ManyBots_AlwaysSendsTheWholeLine()
    {
        var random = new Random(2);
        for (var i = 0; i < 3000; i++)
        {
            var messages = BotChatTyping.Type("i was there, it was not pretty at all", $"Bot{i % 200}", random);
            await Assert.That(messages.Count).IsBetween(1, 3);
            await Assert.That(messages.All(IsClean)).IsTrue();
        }
    }

    [Test]
    public async Task Rhythm_Evening_IsBusierThanTheMorning()
    {
        var day = new DateTime(2026, 7, 8);
        await Assert.That(BotChatRhythm.HourFactor(day.AddHours(20))).IsLessThan(BotChatRhythm.HourFactor(day.AddHours(8)) / 2);

        var random = new Random(4);
        var average = Enumerable.Range(0, 5000).Average(_ => BotChatRhythm.Next(100, 1, random).TotalSeconds);
        await Assert.That(average).IsBetween(90, 110);
    }

    [Test]
    public async Task Rhythm_OneEventAfterTheOther_CalmsDownInBetween()
    {
        var now = new DateTime(2030, 1, 1);
        BotChatRhythm.Excite(now);
        await Assert.That(BotChatRhythm.IsExcited(now.AddMinutes(3))).IsTrue();

        BotChatRhythm.Excite(now.AddMinutes(5));
        await Assert.That(BotChatRhythm.IsExcited(now.AddMinutes(6))).IsFalse();

        BotChatRhythm.Excite(now.AddMinutes(20));
        await Assert.That(BotChatRhythm.IsExcited(now.AddMinutes(21))).IsTrue();
    }

    [Test]
    public async Task Diary_OldOrToldStories_DoNotComeUpAgain()
    {
        var now = new DateTime(2026, 1, 1);
        var diary = new BotChatDiary();
        diary.Note(new BotStoryEntry(BotStory.Died, now, new Dictionary<string, string> { ["foe"] = "Wolf" }, []));
        diary.Note(new BotStoryEntry(BotStory.Died, now.AddMinutes(1), new Dictionary<string, string> { ["foe"] = "Bear" }, []));

        await Assert.That(diary.HasStory(now.AddMinutes(2))).IsTrue();
        await Assert.That(diary.HasStory(now.AddHours(1))).IsFalse();
        await Assert.That(diary.HasStory(now.AddMinutes(2), kind => kind != BotStory.Died)).IsFalse();
        await Assert.That(diary.Take(now.AddMinutes(2), new Random(1), kind => kind != BotStory.Died)).IsNull();
        await Assert.That(diary.Take(now.AddMinutes(2), new Random(1)).Facts["foe"]).IsEqualTo("Bear");
        await Assert.That(diary.Take(now.AddMinutes(2), new Random(1))).IsNull();
    }

    [Test]
    public async Task PlayerMemory_Look_NoticesLevelsAndLongBreaks()
    {
        var now = new DateTime(2026, 1, 1);
        var memory = new BotPlayerMemory();

        await Assert.That(memory.Look([(1, 10)], now).Count).IsEqualTo(0);
        await Assert.That(memory.Look([(1, 11)], now.AddSeconds(10)).Single()).IsEqualTo((1u, BotPlayerNews.LeveledUp));
        await Assert.That(memory.Look([(1, 11)], now.AddMinutes(5)).Count).IsEqualTo(0);
        await Assert.That(memory.Look([(1, 11)], now.AddMinutes(30)).Single()).IsEqualTo((1u, BotPlayerNews.CameBack));
    }

    [Test]
    public async Task PlayerMemory_AFewWords_DoNotReplaceADuel()
    {
        var memory = new BotPlayerMemory();
        memory.Met(1, 2, BotBond.LostToPlayer, DateTime.UtcNow);
        memory.Met(1, 2, BotBond.Talked, DateTime.UtcNow);

        await Assert.That(memory.BondOf(1, 2)).IsEqualTo(BotBond.LostToPlayer);
        await Assert.That(memory.BondOf(2, 2)).IsNull();
    }

    [Test]
    [Arguments("the harbor is nice today", true)]
    [Arguments("ok", false)]
    [Arguments("aaaaaaaaaaaaaaaaaaa", false)]
    [Arguments(null, false)]
    public async Task IsSentence_PlayerLine_TellsWhetherToReact(string message, bool expected)
    {
        await Assert.That(BotChatter.IsSentence(message)).IsEqualTo(expected);
    }

    [Test]
    [Explicit]
    public void Print_Samples()
    {
        var path = Environment.GetEnvironmentVariable("CHAT_SAMPLES");
        if (path == null)
            return;

        var random = new Random();
        var memory = new BotChatMemory();
        var text = new System.Text.StringBuilder();
        for (var i = 0; i < 40; i++)
        {
            var voices = s_voices.OrderBy(_ => random.Next()).ToArray();
            var persona = random.Next(2) == 0;
            var threads = persona ? BotPersonaLines.All[voices[0].Persona.Value].Openers : BotChatLines.World;
            var thread = BotChatLines.PickThread(threads, Slots(), random, memory, out var opener);
            text.AppendLine($"{voices[0].Name}: {opener}");
            foreach (var turn in BotConversation.Answer(thread, voices, Slots(), random, memory))
                text.AppendLine($"   +{turn.At:F0}s {voices[turn.Voice].Name} ({voices[turn.Voice].Persona}): {string.Join(" // ", BotChatTyping.Type(turn.Text, voices[turn.Voice].Name, random))}");
        }

        foreach (var table in BotDialogueLines.All)
        {
            text.AppendLine("--");
            for (var i = 0; i < 6; i++)
            {
                foreach (var turn in BotConversation.Play(table, s_voices, Slots("guild", "npc", "hour"), random, memory))
                    text.AppendLine($"   {s_voices[turn.Voice].Name}: {turn.Text}");
                text.AppendLine();
            }
        }

        File.WriteAllText(path, text.ToString());
    }
}
