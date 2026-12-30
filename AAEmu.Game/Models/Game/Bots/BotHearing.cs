using AAEmu.Game.Models.Game.Crime;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>A crime the way it is talked about in court. Anything without a name is null.</summary>
public record BotCrimeFact(CrimeKind Kind, string What, string Victim, string Zone);

/// <summary>
/// The questioning in front of a jury. The defendant says whether it is guilty, then the bots on the jury take turns
/// with their questions and wait for the answers. A player in the dock is questioned the same way.
/// Bots think on different threads, so everything here is locked.
/// </summary>
public class BotHearing
{
    private enum Turn
    {
        Opening,
        Question,
        Answer,
        Remark,
        Over
    }

    private const int RemarkPercent = 55;
    private const int NamePercent = 30;

    /// <summary>A bot that does not say its line by then has left</summary>
    private static readonly TimeSpan s_botPatience = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan s_playerPatience = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan s_replyGap = TimeSpan.FromSeconds(4);

    private readonly Lock _lock = new();
    private readonly Random _random;
    private readonly uint _defendant;
    private readonly bool _isBot;
    private readonly string _name;
    private readonly int _crimeCount;
    private readonly BotCrimeFact _worst;
    private readonly DateTime _end;
    private readonly Queue<(uint Juror, BotCourtQuestion Question, BotCrimeFact Crime)> _questions = new();

    private Turn _turn;
    private (uint Juror, BotCourtQuestion Question, BotCrimeFact Crime) _open;
    private DateTime _at;
    private DateTime _until;
    private bool _wasAnswered;
    private DateTime _nextReply;

    public BotPlea Plea { get; }

    /// <param name="jurors">The bots on the jury</param>
    /// <param name="rounds">How many questions each of them asks</param>
    /// <param name="end">When the questioning has to be over</param>
    public BotHearing(uint defendant, string name, bool isBot, BotPlea plea, IReadOnlyList<uint> jurors, IReadOnlyList<BotCrimeFact> crimes, int rounds,
        DateTime now, DateTime end, Random random)
    {
        _defendant = defendant;
        _name = name;
        _isBot = isBot;
        _random = random;
        _crimeCount = crimes.Count;
        _end = end;
        Plea = plea;

        var distinct = crimes.Distinct().OrderByDescending(crime => Weight(crime.Kind)).ToList();
        if (distinct.Count == 0)
            distinct.Add(new BotCrimeFact(CrimeKind.None, null, null, null));
        _worst = distinct[0];
        PlanQuestions(jurors, distinct, rounds);

        _turn = Turn.Opening;
        _at = now + Pause(2, 5);
        _until = _at + s_botPatience;
        if (!isBot)
            NextQuestion(now);
    }

    private static int Weight(CrimeKind kind) => kind switch
    {
        CrimeKind.Murder => 3,
        CrimeKind.Theft => 2,
        CrimeKind.Assault => 1,
        _ => 0
    };

    /// <summary>
    /// Every juror asks about another crime, as long as there are enough, and nobody asks the same question again
    /// </summary>
    private void PlanQuestions(IReadOnlyList<uint> jurors, List<BotCrimeFact> crimes, int rounds)
    {
        // The first word of the keys stands for the subject. A bot has already said how it pleads.
        var asked = new HashSet<string>();
        if (_isBot)
            asked.Add(BotCourtLines.HowDoYouPlead.Keys[0]);
        for (var i = 0; i < jurors.Count * rounds; i++)
        {
            var crime = crimes[i % crimes.Count];
            var own = BotCourtLines.About(crime.Kind);
            // About two questions in three are about the crime itself
            var pools = own.Count > 0 && _random.Next(3) > 0 ? new[] { own, BotCourtLines.Common } : [BotCourtLines.Common, own];
            var question = i == 0 && !_isBot ? BotCourtLines.HowDoYouPlead : pools.SelectMany(pool => BotChatLines.Shuffled(pool, _random))
                .FirstOrDefault(candidate => !asked.Contains(candidate.Keys[0]) && candidate.Asks.Any(ask => BotChatLines.TryFill(ask, Slots(crime), out _)));
            if (question == null)
                return;

            asked.Add(question.Keys[0]);
            _questions.Enqueue((jurors[i % jurors.Count], question, crime));
        }
    }

    public bool IsOver(DateTime now)
    {
        lock (_lock)
        {
            MoveOn(now);
            return _turn == Turn.Over;
        }
    }

    /// <summary>
    /// Asked by every bot in court again and again
    /// </summary>
    /// <returns>What the bot says now, null when it is not its turn</returns>
    public string Say(uint speaker, DateTime now)
    {
        lock (_lock)
        {
            MoveOn(now);
            if (now < _at)
                return null;

            switch (_turn)
            {
                case Turn.Opening when speaker == _defendant:
                {
                    var text = Pick(BotCourtLines.Opening(_worst.Kind, Plea), _worst);
                    if (_crimeCount > 1)
                        text += $". {Pick(BotCourtLines.TheOthers(Plea), _worst)}";
                    NextQuestion(now + Reading(text));
                    return text;
                }
                case Turn.Question when speaker == _open.Juror:
                {
                    var text = Pick(_open.Question.Asks, _open.Crime);
                    if (_random.Next(100) < NamePercent && !string.IsNullOrWhiteSpace(_name))
                        text = $"{_name}, {text}";
                    _turn = Turn.Answer;
                    _wasAnswered = false;
                    _at = now + Reading(text);
                    _until = _at + (_isBot ? s_botPatience : s_playerPatience);
                    return text;
                }
                case Turn.Answer when _isBot && speaker == _defendant:
                {
                    var text = Pick(_open.Question.Answers(Plea), _open.Crime);
                    _wasAnswered = true;
                    AfterAnswer(now + Reading(text));
                    return text;
                }
                case Turn.Remark when speaker == _open.Juror:
                {
                    var text = Pick(_wasAnswered ? BotCourtLines.Remarks(_isBot ? Plea : null) : BotCourtLines.NoAnswer, _open.Crime);
                    NextQuestion(now + Reading(text));
                    return text;
                }
                default:
                    return null;
            }
        }
    }

    /// <summary>
    /// A player wrote something in trial chat
    /// </summary>
    public void Heard(uint speaker, DateTime now)
    {
        lock (_lock)
        {
            MoveOn(now);
            if (_isBot || speaker != _defendant || _turn != Turn.Answer)
                return;

            // Players often write more than one line
            _wasAnswered = true;
            AfterAnswer(now + TimeSpan.FromSeconds(6));
        }
    }

    /// <summary>
    /// What a bot in the dock answers a player who asks something
    /// </summary>
    /// <returns>Null when there is nothing to answer or the bot has just answered somebody</returns>
    public string Reply(string message, DateTime now)
    {
        lock (_lock)
        {
            if (!_isBot || now < _nextReply || BotCourtLines.AnswersTo(message, _worst.Kind, Plea) is not { } answers)
                return null;

            _nextReply = now + s_replyGap;
            return Pick(answers, _worst);
        }
    }

    public string LastWords()
    {
        lock (_lock)
            return Pick(BotCourtLines.Closing(Plea), _worst);
    }

    /// <summary>
    /// How long people take to read a line before the next one is written
    /// </summary>
    internal static TimeSpan ReadingTime(string text) => TimeSpan.FromSeconds(2.5 + (text?.Length ?? 0) / 14.0);

    private TimeSpan Reading(string text) => ReadingTime(text) + Pause(0, 3);

    private TimeSpan Pause(double from, double to) => TimeSpan.FromSeconds(from + _random.NextDouble() * (to - from));

    /// <summary>
    /// Goes on without somebody who does not say anything
    /// </summary>
    private void MoveOn(DateTime now)
    {
        if (_turn != Turn.Over && now >= _end)
            _turn = Turn.Over;

        // One step at a time, the next turn starts now
        if (_turn == Turn.Over || now < _until)
            return;

        if (_turn == Turn.Answer && !_isBot)
            StartRemark(now);
        else
            NextQuestion(now);
    }

    private void AfterAnswer(DateTime at)
    {
        if (_random.Next(100) < RemarkPercent)
            StartRemark(at);
        else
            NextQuestion(at);
    }

    private void StartRemark(DateTime at)
    {
        _turn = Turn.Remark;
        _at = at;
        _until = at + s_botPatience;
    }

    private void NextQuestion(DateTime at)
    {
        if (!_questions.TryDequeue(out _open))
        {
            _turn = Turn.Over;
            return;
        }

        _turn = Turn.Question;
        _at = at + Pause(0, 3);
        _until = _at + s_botPatience;
    }

    private string Pick(IReadOnlyList<string> lines, BotCrimeFact crime) => BotChatLines.Pick(lines, Slots(crime), _random);

    private Dictionary<string, string> Slots(BotCrimeFact crime)
    {
        var slots = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(_name))
            slots["name"] = _name;
        if (!string.IsNullOrWhiteSpace(crime.What))
            slots["what"] = crime.What;
        if (!string.IsNullOrWhiteSpace(crime.Victim))
            slots["victim"] = crime.Victim;
        if (!string.IsNullOrWhiteSpace(crime.Zone))
            slots["zone"] = crime.Zone;
        if (_crimeCount > 1)
            slots["count"] = _crimeCount.ToString();
        return slots;
    }
}
