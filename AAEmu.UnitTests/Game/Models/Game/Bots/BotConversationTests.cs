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
            var isTactic = moment is BotPartyMoment.Dodge or BotPartyMoment.Interrupt;
            foreach (var line in BotPartyTalk.Lines[moment])
                await CheckLine(line, hasName ? new Dictionary<string, string> { ["name"] = "Mirabel" } : isTactic ? new Dictionary<string, string> { ["foe"] = "Ogre", ["skill"] = "Slam" } : []);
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
    public async Task Threads_WithWordPools_CanAlwaysBeSaid()
    {
        foreach (var threads in BotChatTopicLines.AllSubjects.Append(BotChatLines.World).Append(BotChatLines.Zone))
        {
            foreach (var thread in threads)
            {
                await CheckLine(thread.Opener, Slots("quest"));
                foreach (var answer in thread.Answers)
                    await CheckLine(answer, Slots("name", "quest"));
            }
        }

        IReadOnlyList<string>[] tables =
        [
            BotChatLines.Ambient, BotChatLines.Greet, BotChatLines.KillTaunt, BotChatLines.Died, BotChatLines.QuestDone, BotChatLines.LevelUpLocal,
            BotChatLines.LevelUpWorld, BotChatLines.WhisperFallback, BotChatTopicLines.Mutter
        ];
        foreach (var line in tables.SelectMany(lines => lines))
            await CheckLine(line, Slots("name", "quest"));
    }

    [Test]
    public async Task PickThread_NumberedWord_IsTheSameInTheAnswer()
    {
        BotChatThread[] threads = [new("i lost my <gear1>", "what <gear1>")];
        for (var seed = 0; seed < 30; seed++)
        {
            var random = new Random(seed);
            var kept = new Dictionary<string, string>();
            var thread = BotChatLines.PickThread(threads, Slots(), random, new BotChatMemory(), out var opener, kept);
            var answer = BotConversation.Answer(thread, s_voices[..2], Slots(), random, new BotChatMemory(), null, kept)[0];

            await Assert.That(answer.Text).IsEqualTo("what " + opener["i lost my ".Length..]);
        }
    }

    [Test]
    [Arguments("Coalition", false, "Coalition", BotLegend.Guild)]
    [Arguments("COALITION", false, "Coalition", BotLegend.Guild)]
    [Arguments("Second", false, "Coalition, second", BotLegend.Guild)]
    [Arguments("Coalition Alts", false, "Coalition", null)]
    [Arguments(null, false, "Coalition", null)]
    [Arguments(null, true, "Coalition", BotLegend.GameMaster)]
    [Arguments("Other", true, "Coalition", BotLegend.GameMaster)]
    [Arguments("Coalition", false, "", null)]
    [Arguments("Coalition", false, null, null)]
    public async Task Legend_GuildAndTag_DecideWhoIsOne(string guild, bool hasGmTag, string guilds, BotLegend? expected)
    {
        await Assert.That(BotLegendLines.Of(guild, hasGmTag, guilds, new Random(1))).IsEqualTo(expected);
    }

    [Test]
    public async Task Legend_GameMasterInFamousGuild_IsSeenAsBoth()
    {
        var random = new Random(3);
        var seen = Enumerable.Range(0, 50).Select(_ => BotLegendLines.Of("Coalition", true, "Coalition", random)).ToHashSet();

        await Assert.That(seen.SetEquals([BotLegend.Guild, BotLegend.GameMaster])).IsTrue();
    }

    [Test]
    public async Task Legends_EveryLine_CanBeSaid()
    {
        foreach (var legend in Enum.GetValues<BotLegend>())
        {
            // Not every game master has a guild
            string[] known = legend == BotLegend.Guild ? ["guild", "quest"] : ["quest"];
            var talk = BotLegendLines.All[legend];
            await Assert.That(talk.ByPersona.Count).IsEqualTo(Enum.GetValues<BotPersona>().Length);

            IReadOnlyList<string>[] tables = [talk.Sighted, talk.Online, talk.Spoke, talk.Asked, talk.Accused, .. talk.ByPersona.Values];
            foreach (var table in tables)
            {
                await Assert.That(table.Distinct().Count()).IsEqualTo(table.Count);
                foreach (var line in table)
                    await CheckLine(line, Slots([.. known, "name"]));
            }

            foreach (var threads in new[] { talk.Talk, talk.Gossip })
            {
                await Assert.That(threads.Select(thread => thread.Opener).Distinct().Count()).IsEqualTo(threads.Count);
                foreach (var thread in threads)
                {
                    await CheckLine(thread.Opener, Slots([.. known, "legend"]));
                    foreach (var answer in thread.Answers)
                        await CheckLine(answer, Slots([.. known, "legend", "name"]));
                }
            }
        }
    }

    /// <summary>What is known about bots that look for a group</summary>
    private static Dictionary<string, string> MarketSlots()
    {
        var slots = Slots("quest", "event");
        slots["wares"] = "12 Iron Ore";
        for (var i = 0; i < s_voices.Length; i++)
        {
            var letter = (char)('a' + i);
            slots[letter.ToString()] = s_voices[i].Name;
            (slots[$"{letter}_role"], slots[$"{letter}_level"], slots[$"{letter}_class"]) = ("healer", "30", "Cleric");
        }

        return slots;
    }

    [Test]
    public async Task Market_EveryLine_CanBeSaid()
    {
        foreach (var table in BotMarketLines.All)
        {
            await Assert.That(table.Select(dialogue => dialogue.Turns[0]).Distinct().Count()).IsEqualTo(table.Count);
            foreach (var turn in table.SelectMany(dialogue => dialogue.Turns))
                await CheckLine(turn[2..], MarketSlots());
        }

        IReadOnlyList<string>[] lines = [BotMarketLines.Bought, BotMarketLines.NeedsThat, BotMarketLines.SellsThat, BotMarketLines.SeenThat, BotMarketLines.OnMyWay, BotMarketLines.InviteMe,
            BotMarketLines.CalledOff];
        foreach (var line in lines.SelectMany(table => table))
            await CheckLine(line, Slots("name", "role"));
        foreach (var line in BotMarketLines.Volunteer.Concat(BotMarketLines.VolunteerPvp).Concat(BotMarketLines.Waiting))
            await CheckLine(line, Slots("name", "role", "where"));
    }

    [Test]
    public async Task Market_CallWithoutAZone_LeavesEnoughToSay()
    {
        // Without a zone the lines that name it are left out
        foreach (var table in new[] { BotMarketLines.Volunteer, BotMarketLines.VolunteerPvp })
            await Assert.That(table.Count(line => !line.Contains("{where}"))).IsGreaterThanOrEqualTo(6);
    }

    [Test]
    public async Task Market_CallForGroup_HasALineForEveryVoice()
    {
        foreach (var (voices, table) in BotMarketLines.Forming.Concat(BotMarketLines.Joining))
        {
            foreach (var dialogue in table)
                await Assert.That(dialogue.Voices).IsEqualTo(voices).Because(dialogue.Turns[0]);
        }
    }

    [Test]
    public async Task Gossip_EveryLine_CanBeSaid()
    {
        var talks = BotGossipLines.Deeds.Values.Append(BotGossipLines.Somebody).Append(BotGossipLines.Guild);
        foreach (var threads in talks.SelectMany(talk => new[] { talk.Likes, talk.Dislikes }))
        {
            await Assert.That(threads.Select(thread => thread.Opener).Distinct().Count()).IsEqualTo(threads.Count);
            foreach (var thread in threads)
            {
                // Whoever is talked about is always named
                await Assert.That(thread.Opener.Contains("{who}") || thread.Opener.Contains("{club}")).IsTrue().Because(thread.Opener);
                await CheckLine(thread.Opener, Slots("who", "club", "what", "where", "foe", "ago"));
                foreach (var answer in thread.Answers)
                    await CheckLine(answer, Slots("who", "club", "what", "where", "foe", "ago", "name"));
            }
        }

        foreach (var line in BotGossipLines.SelfPraised.Concat(BotGossipLines.SelfBlamed))
            await CheckLine(line, Slots("name"));
        foreach (var line in BotGossipLines.MemberPraised.Concat(BotGossipLines.MemberBlamed))
            await CheckLine(line, Slots("name", "club"));
    }

    [Test]
    public async Task Gossip_DeedLines_UseOnlyWhatTheStoryKnows()
    {
        // The facts the bots note for each story
        var known = new Dictionary<BotStory, string[]>
        {
            [BotStory.Died] = ["foe", "where"], [BotStory.LevelUp] = ["what", "where"], [BotStory.BossDown] = ["what", "where"], [BotStory.DungeonCleared] = ["what", "where"],
            [BotStory.PackSold] = ["where"], [BotStory.HouseBuilt] = ["where"], [BotStory.GoalReached] = ["what", "where"]
        };
        foreach (var (kind, talk) in BotGossipLines.Deeds)
        {
            foreach (var line in talk.Likes.Concat(talk.Dislikes).SelectMany(thread => thread.Answers.Append(thread.Opener)))
                await CheckLine(line, Slots([.. known[kind], "who", "ago", "name"]));
        }
    }

    [Test]
    public async Task Likes_ManyPairs_AreMixedAndNeverChange()
    {
        var pairs = Enumerable.Range(0, 2000).Select(i => ($"Judge{i % 50}", $"Subject{i}")).ToList();
        var likes = pairs.Count(pair => BotGossipLines.Likes(pair.Item1, pair.Item2, 45));

        await Assert.That(likes).IsBetween(1000, 1200);
        await Assert.That(pairs.Count(pair => BotGossipLines.Likes(pair.Item1, pair.Item2, 45))).IsEqualTo(likes);
        await Assert.That(pairs.TrueForAll(pair => BotGossipLines.Likes(pair.Item1, pair.Item2, 0))).IsTrue();
        await Assert.That(pairs.Exists(pair => BotGossipLines.Likes(pair.Item1, pair.Item2, 100))).IsFalse();
    }

    [Test]
    public async Task Diary_Recent_LeavesTheStoriesInIt()
    {
        var now = new DateTime(2026, 12, 29, 20, 0, 0, DateTimeKind.Utc);
        var diary = new BotChatDiary();
        diary.Note(new BotStoryEntry(BotStory.PackSold, now.AddHours(-2), new Dictionary<string, string>(), []));
        diary.Note(new BotStoryEntry(BotStory.LevelUp, now.AddMinutes(-5), new Dictionary<string, string>(), []));

        await Assert.That(diary.Recent(now).Select(entry => entry.Kind).SequenceEqual([BotStory.LevelUp])).IsTrue();
        await Assert.That(diary.HasStory(now)).IsTrue();
    }

    [Test]
    [Arguments("WTS iron ore 5g", BotChatOffer.Sells)]
    [Arguments("anyone selling lumber? wtb 100", BotChatOffer.None)]
    [Arguments("wtb Iron Ore", BotChatOffer.Buys)]
    [Arguments("nice weather", BotChatOffer.None)]
    [Arguments(null, BotChatOffer.None)]
    public async Task OfferIn_PlayerLine_TellsWhatItIs(string message, BotChatOffer expected)
    {
        await Assert.That(BotChatLines.OfferIn(message)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("wts iron ore 5g", "Iron Ore", true)]
    [Arguments("wts iron ores", "Iron Ore", true)]
    [Arguments("wts strawberry", "Straw", false)]
    [Arguments("wts [Iron Ore]", "Iron Ore", true)]
    [Arguments("wts ship", "ip", false)]
    [Arguments("wts stuff", "", false)]
    public async Task Mentions_ItemName_HasToBeAWord(string message, string name, bool expected)
    {
        await Assert.That(BotChatLines.Mentions(message, name)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("inv", true)]
    [Arguments("me please", true)]
    [Arguments("healer here inv", true)]
    [Arguments("lfg dps 30", true)]
    [Arguments("LFM need healer", false)]
    [Arguments("who wants to group", false)]
    [Arguments("i was in the harbor and saw a nice ship", false)]
    [Arguments("hello", false)]
    public async Task AnswersCall_ChannelLine_OnlyShortAnswersCount(string message, bool expected)
    {
        await Assert.That(BotOutingRules.AnswersCall(message)).IsEqualTo(expected);
    }

    [Test]
    [Arguments(100, 10, 5000, 200, 1500)]
    [Arguments(100, 10, 1200, 200, 1200)]
    [Arguments(100, 10, 900, 200, 0)]
    [Arguments(0, 10, 900, 200, 0)]
    public async Task WishPrice_Offer_IsFairAndCanBePaid(int unit, int count, int budget, int markup, int expected)
    {
        await Assert.That(BotTrader.WishPrice(unit, count, budget, markup)).IsEqualTo(expected);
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

        foreach (var legend in Enum.GetValues<BotLegend>())
        {
            var talk = BotLegendLines.All[legend];
            var slots = Slots("quest");
            (slots["guild"], slots["legend"]) = ("COALITION", "Plumbo");
            text.AppendLine($"-- {legend}");
            foreach (var threads in new[] { talk.Talk, talk.Gossip, talk.Talk, talk.Gossip })
            {
                var kept = new Dictionary<string, string>();
                var thread = BotChatLines.PickThread(threads, slots, random, memory, out var opener, kept);
                text.AppendLine($"{s_voices[0].Name}: {opener}");
                foreach (var turn in BotConversation.Answer(thread, s_voices, slots, random, memory, null, kept))
                    text.AppendLine($"   +{turn.At:F0}s {s_voices[turn.Voice].Name}: {turn.Text}");
            }

            slots["name"] = "Plumbo";
            foreach (var lines in new[] { talk.Sighted, talk.Sighted, talk.Online, talk.Spoke, talk.Asked, talk.Accused }.Concat(talk.ByPersona.Values))
                text.AppendLine($"   > {BotChatLines.PickFresh(lines, slots, random, memory)}");
        }

        foreach (var (talk, own) in BotGossipLines.Deeds.Values.Append(BotGossipLines.Somebody).Append(BotGossipLines.Somebody).Append(BotGossipLines.Guild).Append(BotGossipLines.Guild)
                     .SelectMany(talk => new[] { (talk.Likes, talk == BotGossipLines.Guild ? BotGossipLines.MemberPraised : BotGossipLines.SelfPraised),
                         (talk.Dislikes, talk == BotGossipLines.Guild ? BotGossipLines.MemberBlamed : BotGossipLines.SelfBlamed) }))
        {
            var slots = Slots();
            (slots["who"], slots["club"], slots["what"], slots["where"], slots["foe"], slots["ago"]) = ("Bren", "Harbor Watch", "Farm Wagon", "Lilyut Hills", "Forest Wolf", "a while ago");
            var kept = new Dictionary<string, string>();
            var thread = BotChatLines.PickThread(talk, slots, random, memory, out var opener, kept);
            text.AppendLine($"GOSSIP {s_voices[0].Name}: {opener}");
            foreach (var turn in BotConversation.Answer(thread, s_voices, slots, random, memory, random.Next(2) == 0 ? own : null, kept))
                text.AppendLine($"   +{turn.At:F0}s {s_voices[turn.Voice].Name}: {turn.Text}");
        }

        foreach (var table in BotMarketLines.All)
        {
            text.AppendLine("-- market");
            for (var i = 0; i < 6; i++)
            {
                foreach (var turn in BotConversation.Play(table, s_voices, MarketSlots(), random, memory, false))
                    text.AppendLine($"   {s_voices[turn.Voice].Name}: {turn.Text}");
                text.AppendLine();
            }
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
