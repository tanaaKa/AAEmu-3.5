using System.Text;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Bots;
using AAEmu.Game.Models.Game.Crime;
using AAEmu.Game.Models.StaticValues;

namespace AAEmu.UnitTests.Game.Models.Game.Bots;

public class BotHearingTests
{
    private const uint Defendant = 1;
    private static readonly uint[] s_jurors = [11, 12, 13];
    private static readonly DateTime s_start = new(2026, 12, 29, 20, 0, 0, DateTimeKind.Utc);
    private static readonly BotCrimeFact s_theft = new(CrimeKind.Theft, "potato", "Zelona", "Solzreed Peninsula");
    private static readonly BotCrimeFact s_murder = new(CrimeKind.Murder, null, "Brannic", "Solzreed Peninsula");
    private static readonly BotCrimeFact s_assault = new(CrimeKind.Assault, null, "Brannic", "Solzreed Peninsula");

    private static BotHearing Create(bool isBot, BotPlea plea, IReadOnlyList<BotCrimeFact> crimes, int seed, IReadOnlyList<uint> jurors = null, int rounds = 2)
    {
        return new BotHearing(Defendant, "Mirelle", isBot, plea, jurors ?? s_jurors, crimes, rounds, s_start, s_start.AddMinutes(3), new Random(seed));
    }

    /// <summary>Lets everybody think once a second until the questioning is over</summary>
    private static List<(double At, uint Speaker, string Text)> Run(BotHearing hearing, IEnumerable<uint> bots, Func<List<(double At, uint Speaker, string Text)>, string> player = null)
    {
        var said = new List<(double At, uint Speaker, string Text)>();
        var speakers = bots.ToList();
        for (var second = 0; second < 600; second++)
        {
            var now = s_start.AddSeconds(second);
            if (hearing.IsOver(now))
                return said;

            foreach (var speaker in speakers)
            {
                if (hearing.Say(speaker, now) is { } text)
                    said.Add((second, speaker, text));
            }

            if (player?.Invoke(said) is { } answer)
            {
                said.Add((second, Defendant, answer));
                hearing.Heard(Defendant, now);
            }
        }

        throw new InvalidOperationException("The questioning never ended");
    }

    private static IEnumerable<uint> Everybody => s_jurors.Prepend(Defendant);

    [Test]
    [Arguments(BotPlea.Innocent)]
    [Arguments(BotPlea.Guilty)]
    public async Task Say_BotOnTrial_PleadsFirstAndAnswersEveryQuestion(BotPlea plea)
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var said = Run(Create(true, plea, [s_theft], seed), Everybody);
            var questions = said.Count(line => line.Speaker != Defendant && IsQuestion(line.Text));

            await Assert.That(said[0].Speaker).IsEqualTo(Defendant);
            await Assert.That(questions).IsEqualTo(6);
            await Assert.That(said.Count(line => line.Speaker == Defendant)).IsEqualTo(7);
            foreach (var juror in s_jurors)
                await Assert.That(said.Any(line => line.Speaker == juror)).IsTrue();
        }
    }

    private static bool IsQuestion(string text)
    {
        var plain = text.Replace("Mirelle, ", "");
        return BotCourtLines.About(CrimeKind.Theft).Concat(BotCourtLines.Common).SelectMany(question => question.Asks)
            .Any(ask => BotChatLines.TryFill(ask, AllSlots(), out var filled) && filled == plain);
    }

    private static Dictionary<string, string> AllSlots() => new()
    {
        ["what"] = s_theft.What, ["victim"] = s_theft.Victim, ["zone"] = s_theft.Zone, ["name"] = "Mirelle", ["count"] = "3"
    };

    [Test]
    public async Task Say_AllBots_EndsWithinThreeMinutes()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var said = Run(Create(true, BotPlea.Innocent, [s_theft, s_murder, s_assault], seed), Everybody);

            await Assert.That(said[^1].At).IsLessThan(180);
        }
    }

    [Test]
    public async Task Say_DefendantLeft_JuryDoesNotWaitForever()
    {
        var said = Run(Create(true, BotPlea.Innocent, [s_theft], 1), s_jurors);

        await Assert.That(said).IsNotEmpty();
    }

    [Test]
    public async Task Say_PlayerOnTrial_IsAskedHowItPleadsFirst()
    {
        var said = Run(Create(false, BotPlea.Innocent, [s_theft], 3), s_jurors);

        await Assert.That(BotCourtLines.HowDoYouPlead.Asks.Any(ask => said[0].Text.EndsWith(ask))).IsTrue();
    }

    [Test]
    public async Task Say_PlayerDoesNotAnswer_JurorNotesTheSilence()
    {
        var said = Run(Create(false, BotPlea.Innocent, [s_theft], 3), s_jurors);

        BotChatLines.TryFill(BotCourtLines.NoAnswer[2], AllSlots(), out var hello);
        await Assert.That(BotCourtLines.NoAnswer.Append(hello).Contains(said[1].Text)).IsTrue();
        await Assert.That(said[1].Speaker).IsEqualTo(said[0].Speaker);
        await Assert.That(said[1].At - said[0].At).IsGreaterThanOrEqualTo(40);
    }

    [Test]
    public async Task Heard_PlayerAnswers_NextQuestionFollowsSooner()
    {
        var said = Run(Create(false, BotPlea.Innocent, [s_theft], 3), s_jurors,
            lines => lines.Count > 0 && lines[^1].Speaker != Defendant && lines[^1].Text.Length > 0 && lines.Count(line => line.Speaker == Defendant) == 0 ? "i did nothing" : null);

        await Assert.That(said[1].Speaker).IsEqualTo(Defendant);
        await Assert.That(said[2].At - said[1].At).IsLessThan(15);
    }

    [Test]
    public async Task IsOver_NoBotsOnTheJury_OverAfterThePlea()
    {
        var said = Run(Create(true, BotPlea.Guilty, [s_murder], 5, []), Everybody);

        await Assert.That(said.Count).IsEqualTo(1);
        await Assert.That(said[0].Speaker).IsEqualTo(Defendant);
    }

    [Test]
    [Arguments("why did you do it?")]
    [Arguments("did you steal the potato")]
    [Arguments("are you guilty")]
    [Arguments("hello?")]
    public async Task Reply_QuestionOfAPlayer_IsAnswered(string message)
    {
        await Assert.That(Create(true, BotPlea.Guilty, [s_theft], 1).Reply(message, s_start)).IsNotNull();
    }

    [Test]
    [Arguments("lol")]
    [Arguments("GUILTY")]
    [Arguments("ok brb")]
    public async Task Reply_NoQuestion_StaysQuiet(string message)
    {
        await Assert.That(Create(true, BotPlea.Guilty, [s_theft], 1).Reply(message, s_start)).IsNull();
    }

    [Test]
    public async Task Reply_ManyQuestionsAtOnce_AnswersOneAtATime()
    {
        var hearing = Create(true, BotPlea.Guilty, [s_theft], 1);

        await Assert.That(hearing.Reply("why?", s_start)).IsNotNull();
        await Assert.That(hearing.Reply("why?", s_start.AddSeconds(1))).IsNull();
        await Assert.That(hearing.Reply("why?", s_start.AddSeconds(5))).IsNotNull();
    }

    [Test]
    public async Task Lines_NothingKnownAboutTheCrime_ThereIsAlwaysSomethingToSay()
    {
        var nothing = new Dictionary<string, string>();
        foreach (var plea in Enum.GetValues<BotPlea>())
        {
            var lists = Enum.GetValues<CrimeKind>().Select(kind => BotCourtLines.Opening(kind, plea))
                .Concat([BotCourtLines.Closing(plea), BotCourtLines.TheOthers(plea), BotCourtLines.Remarks(plea), BotCourtLines.Remarks(null), BotCourtLines.NoAnswer])
                .Concat(Enum.GetValues<CrimeKind>().SelectMany(BotCourtLines.About).Concat(BotCourtLines.Common).Select(question => question.Answers(plea)));
            foreach (var lines in lists)
                await Assert.That(BotChatLines.Pick(lines, nothing, new Random(1))).IsNotNull();
        }
    }

    [Test]
    [Arguments("Potato (Housing)", "potato")]
    [Arguments("Large Cotton", "large cotton")]
    [Arguments(null, null)]
    public async Task PlainName_OfAStolenThing_FitsIntoASentence(string name, string expected)
    {
        await Assert.That(BotJusticeRules.PlainName(name)).IsEqualTo(expected);
    }

    [Test]
    public async Task GetTrialChat_TwoCourtroomsOfOneSide_DoNotShareAChannel()
    {
        var chat = new ChatManager();
        var first = new TrialCourtRoom { Id = 1, Faction = FactionsEnum.NuiaAlliance };
        var second = new TrialCourtRoom { Id = 2, Faction = FactionsEnum.NuiaAlliance };

        await Assert.That(chat.GetTrialChat(first)).IsNotSameReferenceAs(chat.GetTrialChat(second));
        await Assert.That(chat.GetTrialChat(first)).IsSameReferenceAs(chat.GetTrialChat(first));
    }

    /// <summary>Unit tests do not show whether talk sounds natural, set COURT_SAMPLES to a file and read it</summary>
    [Test]
    [Explicit]
    public void Print_Samples()
    {
        if (Environment.GetEnvironmentVariable("COURT_SAMPLES") is not { } path)
            return;

        var text = new StringBuilder();
        BotCrimeFact[][] records = [[s_theft], [s_murder], [s_assault], [s_theft, s_theft, s_murder], []];
        foreach (var record in records)
        {
            foreach (var plea in Enum.GetValues<BotPlea>())
            {
                var hearing = Create(true, plea, record, Random.Shared.Next());
                text.AppendLine($"== {string.Join(", ", record.Select(crime => crime.Kind))} / {plea}");
                foreach (var (at, speaker, line) in Run(hearing, Everybody))
                    text.AppendLine($"{at,4}s {(speaker == Defendant ? "DOCK" : $"  juror {speaker}")}: {line}");
                foreach (var ask in new[] { "why did you do it?", "who else was there?", "are you sorry" })
                    text.AppendLine($"      player: {ask} -> {BotChatLines.Pick(BotCourtLines.AnswersTo(ask, record.FirstOrDefault()?.Kind ?? CrimeKind.None, plea), AllSlots(), Random.Shared)}");
                text.AppendLine($"      last words: {hearing.LastWords()}");
            }
        }

        File.WriteAllText(path, text.ToString());
    }
}
