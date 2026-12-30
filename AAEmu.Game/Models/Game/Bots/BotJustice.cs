using System.Collections.Concurrent;
using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Crime;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Utils;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What the justice system has a bot doing</summary>
public enum BotJusticeRole
{
    None,

    /// <summary>Arrested and waiting in the cell next to the court</summary>
    Arrested,

    /// <summary>In the dock while its trial runs</summary>
    OnTrial,

    /// <summary>On a jury seat</summary>
    Juror,

    /// <summary>Sitting out its sentence</summary>
    Jailed
}

/// <summary>
/// The choices a bot makes about crime and trials, kept apart from the game so they can be tested
/// </summary>
public static class BotJusticeRules
{
    /// <summary>
    /// Whether a bot is one of those that steal crops
    /// </summary>
    public static bool IsThief(string botName, int percent)
    {
        return BotGrowthRules.Lot(botName, 6) < percent;
    }

    /// <summary>
    /// Whether a bot is one of those that can be called for jury duty
    /// </summary>
    public static bool IsJuror(bool enabled, string botName, int percent, int level, int minLevel)
    {
        return enabled && level >= minLevel && BotGrowthRules.Lot(botName, 7) < percent;
    }

    /// <summary>
    /// Whether a thief takes a plant that is not its own
    /// </summary>
    /// <param name="ownerIsBot">Null when the owner is not online, so nobody can tell</param>
    public static bool MaySteal(bool thief, bool ownedByCharacter, uint ownerId, uint characterId, bool? ownerIsBot, bool robPlayers)
    {
        if (!thief || !ownedByCharacter || ownerId == 0 || ownerId == characterId)
            return false;

        return robPlayers || ownerIsBot == true;
    }

    /// <summary>
    /// What a juror votes for. The more crimes on record, the harder the sentence.
    /// </summary>
    /// <param name="crimes">How many reported crimes the trial is about</param>
    /// <param name="mercyRoll">0 to 99</param>
    /// <param name="moodRoll">Any number, makes jurors differ by one step</param>
    public static TrialSentenceResult Verdict(int crimes, int mercyRoll, int mercyPercent, int moodRoll)
    {
        if (mercyRoll < mercyPercent)
            return TrialSentenceResult.NotGuilty;

        var severity = 1 + Math.Max(0, crimes) / 3 + (Math.Abs(moodRoll) % 3 - 1);
        return (TrialSentenceResult)Math.Clamp(severity + 1, (int)TrialSentenceResult.Guilty1, (int)TrialSentenceResult.Guilty5);
    }

    /// <summary>
    /// The name of a stolen thing in the middle of a sentence, without what the game data adds in brackets
    /// </summary>
    public static string PlainName(string name)
    {
        var bracket = name?.IndexOf('(') ?? -1;
        return (bracket > 0 ? name[..bracket] : name)?.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Whether one more bot may take a seat on a jury
    /// </summary>
    public static bool MayJoinJury(int botsOnJury, int maxBots, int freeSeats)
    {
        return freeSeats > 0 && botsOnJury < maxBots;
    }
}

/// <summary>
/// Takes a bot through the justice system the way a client would: an arrested bot pleads guilty or asks for a
/// trial, stands in the dock and sits out its sentence. Other bots take a jury seat and vote, and report the
/// footprints and bloodstains they notice. The game only tells clients where to go, so the bot moves itself.
/// </summary>
public class BotJustice(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private const float PlaceRadius = 8f;
    private const float ReportReach = 3f;

    private static readonly TimeSpan s_checkInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_hearingInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan s_longestHearing = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan s_idleInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_reportTime = TimeSpan.FromSeconds(40);
    private static int s_arrests;
    private static int s_trialsAsked;
    private static int s_pleas;
    private static int s_juryDuties;
    private static int s_verdicts;
    private static int s_reports;
    private static int s_jailed;
    private static int s_chatLines;
    private static int s_courtLines;
    private static readonly Lock s_juryLock = new();
    private static readonly ConcurrentDictionary<uint, BotHearing> s_hearings = new();
    private static readonly ConcurrentDictionary<(uint Trial, TrialStep Step), int> s_chimes = new();

    private DateTime _nextCheck;
    private DateTime _nextIdleCheck;
    private DateTime _actAt;
    private Vector3? _before;
    private Vector3? _lastFree;
    private Doodad _evidence;
    private DateTime _reportUntil;
    private DateTime _nextWalk;
    private uint _trialId;
    private TrialStep _actedAtStep = TrialStep.Invalid;
    private bool _replied;
    private bool _saidLastWords;
    private readonly HashSet<uint> _seenEvidence = [];
    private readonly HashSet<(uint Trial, TrialStep Step)> _heardOf = [];
    private DateTime _nextJailLine;
    private int _jailMinutes;
    private bool _wasTried;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For /bot info</summary>
    public static string Diagnostics =>
        $"{s_arrests} bots arrested ({s_trialsAsked} asked for a trial, {s_pleas} pleaded guilty), {s_jailed} jailed, "
        + $"{s_juryDuties} jury seats taken, {s_verdicts} verdicts given, {s_reports} crimes reported, {s_chatLines} lines about trials in faction chat, {s_courtLines} lines in trial chat";

    public BotJusticeRole Role { get; private set; }

    /// <summary>While this is true the bot does nothing else</summary>
    public bool IsBusy => Role != BotJusticeRole.None || _evidence != null;

    public string Status => Role switch
    {
        BotJusticeRole.Arrested => "arrested",
        BotJusticeRole.OnTrial => "on trial",
        BotJusticeRole.Juror => "on a jury",
        BotJusticeRole.Jailed => "in jail",
        _ => _evidence != null ? "reporting a crime" : ""
    };

    public void Reset()
    {
        Role = BotJusticeRole.None;
        _before = null;
        _lastFree = null;
        _evidence = null;
        _trialId = 0;
        _replied = false;
        _actedAtStep = TrialStep.Invalid;
        _seenEvidence.Clear();
        _heardOf.Clear();
        _wasTried = false;
    }

    /// <summary>
    /// A line about the bot's own arrest, sentence or release
    /// </summary>
    private void SayOwn(Character character, BotTrialChat what, int minDelay, int maxDelay)
    {
        if (Random.Shared.Next(100) >= Config.TrialChatOwnPercent)
            return;

        bot.Social.Chatter.SayAboutTrial(character, what, character.Name, _jailMinutes, minDelay, maxDelay);
        Interlocked.Increment(ref s_chatLines);
    }

    /// <summary>
    /// Faction chat goes off at every stage of a trial: a few of the bots that have nothing to do with it shout along
    /// </summary>
    private void ChimeIn(Character character, List<TrialData> trials)
    {
        if (!Config.TrialChat || Config.TrialChatPercent <= 0)
            return;

        var motherFaction = character.Faction?.MotherId ?? default;
        foreach (var trial in trials)
        {
            if (trial.CourtRoom?.Faction != motherFaction || trial.DefendantId == character.Id)
                continue;
            if (!_heardOf.Add((trial.Id, trial.Step)))
                continue;
            if (_heardOf.Count > 200)
                _heardOf.Clear();

            var jailed = trial.Defendant?.Buffs.CheckBuffTag((uint)BuffConstants.TagPrisoner) ?? false;
            var moment = BotJusticeLines.BystanderMoment(trial.Step, jailed);
            if (moment == null)
                continue;

            var key = (trial.Id, trial.Step);
            if (!BotJusticeLines.MayChime(Random.Shared.Next(100), Config.TrialChatPercent, s_chimes.GetValueOrDefault(key), Config.TrialChatMaxLines))
                continue;

            if (s_chimes.Count > 500)
                s_chimes.Clear();
            s_chimes.AddOrUpdate(key, 1, (_, said) => said + 1);

            // Spread over most of a minute, the way a chat fills up
            bot.Social.Chatter.SayAboutTrial(character, moment.Value, trial.DefendantName, trial.JailTime, 1, 45);
            Interlocked.Increment(ref s_chatLines);
        }
    }

    /// <summary>
    /// Called on every decision tick, before anything else the bot does
    /// </summary>
    /// <returns>True while the justice system has the bot</returns>
    public bool Update(Character character, DateTime now)
    {
        if (!Config.Justice)
            return false;
        if (now < _nextCheck)
            return IsBusy;
        _nextCheck = now + s_checkInterval;

        try
        {
            var trials = TrialManager.Instance.GetTrials();
            var own = trials.FirstOrDefault(trial => trial.DefendantId == character.Id && trial.Step < TrialStep.Cleanup);
            if (own != null)
            {
                _evidence = null;
                return UpdateDefendant(character, own, now);
            }

            if (character.Buffs.CheckBuffTag((uint)BuffConstants.TagPrisoner))
                return UpdateJail(character);

            var seat = trials.SelectMany(trial => trial.Jury.Values.Select(box => (Trial: trial, Box: box)))
                .FirstOrDefault(entry => entry.Box.JuryMember == character && entry.Trial.Step < TrialStep.Cleanup);
            if (seat.Trial != null)
                return UpdateJuror(character, seat.Trial, seat.Box, now);

            if (Role != BotJusticeRole.None)
                Release(character);
            _lastFree = character.Transform.World.Position;

            if (_evidence != null)
                return UpdateReport(character, now);

            ChimeIn(character, trials);

            if (!character.IsInBattle && !character.IsDead)
            {
                // A free seat holds up the whole court, the rest can wait
                var hasSeat = TakeJurySeat(character, trials);
                if (now >= _nextIdleCheck)
                {
                    _nextIdleCheck = now + s_idleInterval;
                    KeepJuryPoints(character);
                    if (!hasSeat)
                        LookForEvidence(character, now);
                }
            }

            return IsBusy;
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name} had trouble with the justice system");
            return IsBusy;
        }
    }

    private bool UpdateDefendant(Character character, TrialData trial, DateTime now)
    {
        if (_trialId != trial.Id)
        {
            // The game may have moved the bot to its cell already
            _before ??= _lastFree ?? character.Transform.World.Position;
            _trialId = trial.Id;
            _replied = false;
            _actedAtStep = TrialStep.Invalid;
            _saidLastWords = false;
            _actAt = now + TimeSpan.FromSeconds(Random.Shared.Next(6, 25));
            Interlocked.Increment(ref s_arrests);
            Logger.Info($"Bot {bot.Name} was arrested with {character.CrimePoint} crime points");
            _jailMinutes = 0;
            SayOwn(character, BotTrialChat.Arrested, 3, 12);
        }

        _jailMinutes = trial.JailTime;
        _wasTried = trial.Step > TrialStep.DefendantAwaitingTrial && trial.Step != TrialStep.PleadGuilty;

        if (trial.Step == TrialStep.DefendantAwaitingTrial)
        {
            Role = BotJusticeRole.Arrested;
            StandAt(character, trial.CourtRoom?.Jail?.X, trial.CourtRoom?.Jail?.Y, trial.CourtRoom?.Jail?.Z);
            if (!_replied && now >= _actAt)
            {
                _replied = true;
                var wantsTrial = Random.Shared.Next(100) < Config.TrialPercent;
                Interlocked.Increment(ref wantsTrial ? ref s_trialsAsked : ref s_pleas);

                // Field order of CSReplyImprisonOrTrialPacket
                bot.Send<CSReplyImprisonOrTrialPacket>(stream => stream.Write(wantsTrial));
            }

            return true;
        }

        Role = BotJusticeRole.OnTrial;
        StandAt(character, trial.CourtRoom?.Defendant?.X, trial.CourtRoom?.Defendant?.Y, trial.CourtRoom?.Defendant?.Z);
        if (trial.Step == TrialStep.ConfirmCriminalRecord)
        {
            TakePart(character, HearingOf(trial, now), now);
            return true;
        }

        if (trial.Step == TrialStep.ClosingStatement && _actedAtStep != trial.Step)
        {
            if (!_saidLastWords && s_hearings.TryGetValue(trial.Id, out var hearing))
            {
                var lastWords = hearing.LastWords();
                _saidLastWords = true;
                _actAt = now + BotHearing.ReadingTime(lastWords) + TimeSpan.FromSeconds(Random.Shared.Next(4, 9));
                SayInCourt(lastWords, now + TimeSpan.FromSeconds(2));
                return true;
            }

            if (_saidLastWords && now < _actAt)
                return true;

            _actedAtStep = trial.Step;
            var trialId = trial.Id;
            bot.Send<CSSkipFinalStatementPacket>(stream => stream.Write(trialId));
        }

        return true;
    }

    /// <summary>
    /// The questioning of a trial, the first bot that asks for it sets it up
    /// </summary>
    /// <returns>Null when nobody would read it</returns>
    private static BotHearing HearingOf(TrialData trial, DateTime now)
    {
        if (!Config.Chatter || !Config.CourtChat || trial.Defendant == null)
            return null;
        if (s_hearings.TryGetValue(trial.Id, out var running))
            return running;
        if (!BotChatter.HasReaders(now))
            return null;

        foreach (var over in s_hearings.Keys.Except(TrialManager.Instance.GetTrials().Select(other => other.Id)).ToList())
            s_hearings.TryRemove(over, out _);

        // A trial that ends in the middle of a question looks odd, so there is some time left for those who still read
        var end = trial.CurrentStepEndTime - TimeSpan.FromSeconds(45);
        if (end > now + s_longestHearing)
            end = now + s_longestHearing;
        var jurors = trial.Jury.Values.Where(box => box.JuryMember != null && !box.ConfirmTestimony && BotManager.IsBot(box.JuryMember))
            .Select(box => box.JuryMember.Id).ToList();
        var plea = Random.Shared.Next(100) < Config.CourtAdmitPercent ? BotPlea.Guilty : BotPlea.Innocent;
        var hearing = new BotHearing(trial.DefendantId, trial.DefendantName, BotManager.IsBot(trial.Defendant), plea, jurors, FactsOf(trial),
            Math.Max(0, Config.CourtQuestions), now, end, Random.Shared);
        return s_hearings.GetOrAdd(trial.Id, hearing);
    }

    /// <summary>
    /// What the record says, with the names a person would use
    /// </summary>
    private static List<BotCrimeFact> FactsOf(TrialData trial)
    {
        return trial.EvidenceList.ToList().Select(crime =>
        {
            var what = crime.DoodadTemplate == 0 ? null : LocalizationManager.Instance.Get("doodad_almighties", "name", crime.DoodadTemplate);
            var victim = crime.Victim == 0 ? null : NameManager.Instance.GetCharacterName(crime.Victim);
            var zone = ZoneManager.Instance.GetZoneById(crime.ZoneKey);
            return new BotCrimeFact(crime.CrimeKind, BotJusticeRules.PlainName(what), victim, zone == null ? null : BotChatter.ZoneName(zone.GroupId));
        }).ToList();
    }

    /// <summary>
    /// Says the bot's next line in court
    /// </summary>
    /// <returns>True while the questioning goes on</returns>
    private bool TakePart(Character character, BotHearing hearing, DateTime now)
    {
        if (hearing == null || hearing.IsOver(now))
            return false;

        _nextCheck = now + s_hearingInterval;
        SayInCourt(hearing.Say(character.Id, now), now);
        return true;
    }

    private void SayInCourt(string text, DateTime at)
    {
        if (text == null)
            return;

        bot.Social.Chatter.SayInCourt(text, at);
        Interlocked.Increment(ref s_courtLines);
    }

    /// <summary>
    /// Somebody wrote in trial chat and the bot is in the same courtroom
    /// </summary>
    public void HeardInCourt(Character character, uint senderId, string message)
    {
        if (Role is not (BotJusticeRole.OnTrial or BotJusticeRole.Juror) || !s_hearings.TryGetValue(_trialId, out var hearing))
            return;
        if (WorldManager.Instance.GetCharacterById(senderId) is not { } sender || BotManager.IsBot(sender))
            return;

        var now = DateTime.UtcNow;
        hearing.Heard(senderId, now);
        if (Role == BotJusticeRole.OnTrial)
            SayInCourt(hearing.Reply(message, now), now + TimeSpan.FromSeconds(Random.Shared.Next(3, 7)));
    }

    private bool UpdateJail(Character character)
    {
        if (Role != BotJusticeRole.Jailed)
        {
            _before ??= character.Transform.World.Position;
            Role = BotJusticeRole.Jailed;
            Interlocked.Increment(ref s_jailed);
            SayOwn(character, BotTrialChat.Jailed, 3, 15);
            _nextJailLine = DateTime.UtcNow + TimeSpan.FromMinutes(Math.Max(1, Config.JailChatMinutes));
        }
        else if (Config.JailChatMinutes > 0 && DateTime.UtcNow >= _nextJailLine)
        {
            _nextJailLine = DateTime.UtcNow + TimeSpan.FromMinutes(Config.JailChatMinutes + Random.Shared.Next(0, 3));
            SayOwn(character, BotTrialChat.JailTime, 1, 20);
        }

        var motherFaction = character.Faction?.MotherId ?? default;
        var jail = AppConfiguration.Instance.Justice.Jails.FirstOrDefault(entry => entry.Faction == motherFaction)
                   ?? AppConfiguration.Instance.Justice.Jails.FirstOrDefault();
        StandAt(character, jail?.Pos?.X, jail?.Pos?.Y, jail?.Pos?.Z);
        return true;
    }

    private bool UpdateJuror(Character character, TrialData trial, TrialJuryBox box, DateTime now)
    {
        if (Role != BotJusticeRole.Juror || _trialId != trial.Id)
        {
            _before ??= character.MainWorldPosition?.World.Position ?? character.Transform.World.Position;
            Role = BotJusticeRole.Juror;
            _trialId = trial.Id;
            _actedAtStep = TrialStep.Invalid;
            _actAt = default;
        }

        var seat = box.Seat?.Transform.World.Position;
        StandAt(character, seat?.X, seat?.Y, seat?.Z);
        SitDown(character, box.Seat);

        if (trial.Step is not (TrialStep.ConfirmCriminalRecord or TrialStep.JuryVerdict) || _actedAtStep == trial.Step)
            return true;

        // The record is confirmed when all questions are asked
        if (trial.Step == TrialStep.ConfirmCriminalRecord && TakePart(character, HearingOf(trial, now), now))
            return true;

        if (_actAt == default)
        {
            // Reading the record and making up its mind takes a juror a moment
            _actAt = now + TimeSpan.FromSeconds(Random.Shared.Next(8, 30));
            return true;
        }

        if (now < _actAt)
            return true;

        _actAt = default;
        _actedAtStep = trial.Step;
        var trialId = trial.Id;
        var seatId = box.SeatId;
        if (trial.Step == TrialStep.ConfirmCriminalRecord)
        {
            // Field order of CSJuryEndTestimonyPacket
            bot.Send<CSJuryEndTestimonyPacket>(stream =>
            {
                stream.Write(trialId);
                stream.Write(seatId);
            });
            return true;
        }

        var sentence = (byte)BotJusticeRules.Verdict(trial.EvidenceList?.Count ?? 0, Random.Shared.Next(100),
            Config.JuryMercyPercent, Random.Shared.Next());

        // Field order of CSJuryVerdictPacket
        bot.Send<CSJuryVerdictPacket>(stream =>
        {
            stream.Write(trialId);
            stream.Write(seatId);
            stream.Write(sentence);
        });
        Interlocked.Increment(ref s_verdicts);
        if (Random.Shared.Next(100) < Config.TrialChatOwnPercent / 2)
        {
            bot.Social.Chatter.SayAboutTrial(character, BotTrialChat.JurorVoted, trial.DefendantName, trial.JailTime, 2, 15);
            Interlocked.Increment(ref s_chatLines);
        }

        return true;
    }

    private static void SitDown(Character character, Doodad chair)
    {
        if (chair != null && character.Bonding == null && !character.IsRiding && chair.Seat.HasFreeSeat(chair.ObjId) && BotChair.SeatOf(chair) is { } seat)
            BotGatherer.UseDoodad(character, chair, seat.SkillId);
    }

    /// <summary>
    /// The trial or the sentence is over: back to where the bot was
    /// </summary>
    private void Release(Character character)
    {
        var role = Role;
        Role = BotJusticeRole.None;
        _trialId = 0;
        _replied = false;
        _actedAtStep = TrialStep.Invalid;

        var back = _before;
        _before = null;
        character.LeaveSeat();
        character.MainWorldPosition = null;
        character.DisabledSetPosition = false;
        if (back.HasValue)
            BotManager.Instance.Teleport(bot, back.Value.X, back.Value.Y, back.Value.Z);

        if (role == BotJusticeRole.Jailed)
            SayOwn(character, BotTrialChat.Released, 3, 15);
        else if (role == BotJusticeRole.OnTrial && _wasTried)
            SayOwn(character, BotTrialChat.Acquitted, 3, 15);
        _wasTried = false;

        Logger.Info($"Bot {bot.Name} is free again after being {role}");
    }

    /// <summary>
    /// Puts the bot where the game told its client to go, and keeps it there
    /// </summary>
    private void StandAt(Character character, float? x, float? y, float? z)
    {
        bot.Mover.Stop();
        if (!x.HasValue || !y.HasValue || !z.HasValue)
            return;

        var place = new Vector3(x.Value, y.Value, z.Value);
        if (MathUtil.CalculateDistance(character.Transform.World.Position, place) <= PlaceRadius)
            return;

        // The game waits for a client to say the teleport ended, which a bot never does
        character.DisabledSetPosition = false;
        BotManager.Instance.Teleport(bot, place.X, place.Y, place.Z);
    }

    /// <summary>
    /// The game only calls characters with jury points for jury duty, and bots do not do the quest that gives them
    /// </summary>
    private void KeepJuryPoints(Character character)
    {
        if (character.JuryPoint <= 0 && BotJusticeRules.IsJuror(true, bot.Name, Config.JurorPercent, character.Level, Config.JurorMinLevel))
            character.JuryPoint = 1;
    }

    /// <returns>True when the bot answered a call for jurors</returns>
    private bool TakeJurySeat(Character character, List<TrialData> trials)
    {
        if (character.JuryPoint <= 0 || bot.Social.Leader != null || character.IsInDuel
            || character.Transform.InstanceId != WorldManager.DefaultInstanceId
            || character.CrimePoint >= CrimeManager.WantedCrimePointThreshold
            || !BotJusticeRules.IsJuror(true, bot.Name, Config.JurorPercent, character.Level, Config.JurorMinLevel))
            return false;

        var motherFaction = character.Faction?.MotherId ?? default;
        foreach (var trial in trials)
        {
            if (trial.Step != TrialStep.AwaitingJurySummons || trial.CourtRoom?.Faction != motherFaction || trial.DefendantId == character.Id)
                continue;

            // One bot after the other, or they would take the seats kept for players
            lock (s_juryLock)
            {
                var free = trial.Jury.Values.Count(box => box.JuryMember == null);
                var bots = trial.Jury.Values.Count(box => box.JuryMember != null && BotManager.IsBot(box.JuryMember));
                if (!BotJusticeRules.MayJoinJury(bots, Config.JuryMaxBots, free))
                    continue;

                var trialId = trial.Id;
                // Field order of CSReplyInviteJuryPacket
                bot.Send<CSReplyInviteJuryPacket>(stream =>
                {
                    stream.Write(true);
                    stream.Write(trialId);
                });
            }

            if (trial.Jury.Values.All(box => box.JuryMember != character))
                return false;

            Interlocked.Increment(ref s_juryDuties);
            _nextCheck = default;
            return true;
        }

        return false;
    }

    /// <summary>
    /// What is left of a crime and not reported yet
    /// </summary>
    private static bool IsEvidence(Doodad doodad)
    {
        return doodad.ObjId != 0 && doodad.OwnerType == DoodadOwnerType.Character && doodad.OwnerId != 0
               && doodad.CurrentFuncs?.Any(func => func.FuncType == "DoodadFuncEvidenceItemLoot") == true;
    }

    private void LookForEvidence(Character character, DateTime now)
    {
        if (!Config.ReportCrimes || Config.ReportCrimePercent <= 0)
            return;

        var mayWalk = !character.IsRiding && bot.Brain.IsFreeToGo(character);
        foreach (var doodad in WorldManager.GetAround<Doodad>(character, Config.ReportCrimeRadius))
        {
            if (!IsEvidence(doodad) || doodad.OwnerId == character.Id)
                continue;

            // The game only takes a report from somebody who stands next to the evidence
            if (!mayWalk && character.GetDistanceTo(doodad, true) > ReportReach)
                continue;

            // One look at each piece of evidence, whether the bot reports it or walks on
            if (!_seenEvidence.Add(doodad.ObjId))
                continue;
            if (_seenEvidence.Count > 200)
                _seenEvidence.Clear();
            if (Random.Shared.Next(100) >= Config.ReportCrimePercent)
                continue;

            _evidence = doodad;
            _reportUntil = now + s_reportTime;
            _nextWalk = default;
            _nextCheck = default;
            return;
        }
    }

    /// <summary>
    /// Walks up to the evidence and reports it
    /// </summary>
    /// <returns>False when the bot is done with it</returns>
    private bool UpdateReport(Character character, DateTime now)
    {
        var evidence = _evidence;
        if (character.IsInBattle || now >= _reportUntil || !IsEvidence(evidence))
        {
            _evidence = null;
            return false;
        }

        _nextCheck = now + TimeSpan.FromSeconds(1);
        if (character.GetDistanceTo(evidence, true) > ReportReach)
        {
            if (now >= _nextWalk)
            {
                _nextWalk = now + s_checkInterval;
                bot.Mover.Goto(BotSteering.ApproachPoint(character.Transform.World.Position, evidence.Transform.World.Position, 1f));
            }

            return true;
        }

        _evidence = null;
        bot.Mover.Stop();
        var objId = evidence.ObjId;
        // Field order of CSReportCrimePacket
        bot.Send<CSReportCrimePacket>(stream =>
        {
            stream.WriteBc(objId);
            stream.Write(0u);
            stream.Write(0u);
            stream.Write(0u);
            stream.Write("");
        });

        // Reported evidence changes or goes away, a refused report leaves it as it was
        if (!IsEvidence(evidence))
            Interlocked.Increment(ref s_reports);
        return false;
    }
}
