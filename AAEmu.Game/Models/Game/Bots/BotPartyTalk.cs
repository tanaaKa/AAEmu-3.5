using System.Collections.Concurrent;

using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Chat;
using AAEmu.Game.Models.Game.Team;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Something in a group a bot has a few words for
/// </summary>
public enum BotPartyMoment
{
    Pull,
    LowMana,
    LowHealth,

    /// <summary>The bot is the healer and {name} is in trouble</summary>
    PatientLow,

    /// <summary>{name} died</summary>
    MemberDown,

    /// <summary>A long fight is over and won</summary>
    FightWon,

    /// <summary>There is something to roll for</summary>
    Roll
}

/// <summary>
/// What a bot says in party and raid chat about the fight they are in. Only in groups with a player in them, and
/// the whole group together does not say more than a line every now and then.
/// </summary>
public class BotPartyTalk(Bot bot)
{
    private static readonly TimeSpan s_gap = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan s_longFight = TimeSpan.FromSeconds(20);

    /// <summary>When each group may hear the next remark, by the id of the group</summary>
    private static readonly ConcurrentDictionary<uint, DateTime> s_nextRemark = new();
    private static readonly ConcurrentDictionary<uint, DateTime> s_nextTalk = new();

    private readonly HashSet<uint> _down = [];
    private DateTime _fightSince;
    private bool _isDry;
    private bool _isHurt;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    public static readonly IReadOnlyDictionary<BotPartyMoment, IReadOnlyList<string>> Lines = new Dictionary<BotPartyMoment, IReadOnlyList<string>>
    {
        [BotPartyMoment.Pull] =
        [
            "pulling", "here we go", "inc", "incoming", "on this one", "going in", "ready or not", "eyes up", "this one first", "engaging. fancy word", "ok go", "got one", "heads up"
        ],
        [BotPartyMoment.LowMana] =
        [
            "low mana", "oom soon", "nearly dry here", "mana?", "running on fumes", "out of mana, give me a sec", "oom, hitting it with my bare hands now", "need to drink after this", "my blue bar is gone",
            "slow down a bit, no mana"
        ],
        [BotPartyMoment.LowHealth] =
        [
            "heal pls", "low", "ow ow ow", "im getting <bad> hits here", "a little help", "heal? please?", "this hurts", "nearly dead, no pressure", "tell my <pet> i love him", "red bar is very small"
        ],
        [BotPartyMoment.PatientLow] =
        [
            "hang on {name}", "healing {name}", "i got you {name}", "{name} stop bleeding", "on it {name}", "dont you die {name}", "{name} low, healing"
        ],
        [BotPartyMoment.MemberDown] =
        [
            "{name} is down", "rez {name}", "we lost {name}", "oh no {name}", "o7 {name}", "{name}!!", "wait for {name}", "someone get {name} up", "{name} was so young"
        ],
        [BotPartyMoment.FightWon] =
        [
            "gj", "nice", "clean", "well done all", "that was a long one", "phew", "everyone ok?", "next", "ok that was <good>", "good work", "we did it", "easy. sort of", "teamwork", "that got <very> close"
        ],
        [BotPartyMoment.Roll] =
        [
            "gl", "come on, high roll", "i never win these", "good luck all", "big number please", "need that so much", "its mine, i can feel it", "whoever wins, use it well", "rolling"
        ]
    };

    public void Reset()
    {
        _down.Clear();
        _fightSince = default;
        _isDry = false;
        _isHurt = false;
    }

    /// <summary>
    /// Runs every two seconds: looks at the group and says something when there is a reason to
    /// </summary>
    public void Update(Character character, DateTime now)
    {
        if (Config.ChatPartyPercent <= 0 || !bot.Party.IsTogether(now))
            return;

        var team = TeamManager.Instance.GetActiveTeamByUnit(character.Id);
        if (team == null)
            return;

        var members = bot.Party.Members(character);
        var hasPlayer = members.Exists(member => !BotManager.IsBot(member));

        // Everything is noted before anybody speaks, so nothing comes up late
        var isFighting = character.IsInBattle;
        var hasStarted = isFighting && _fightSince == default;
        var hasWon = !isFighting && _fightSince != default && now - _fightSince >= s_longFight;
        if (hasStarted)
            _fightSince = now;
        else if (!isFighting)
            _fightSince = default;

        var isDry = character.MaxMp > 0 && character.Mp * 100L / character.MaxMp < 18;
        var ranDry = isDry && !_isDry;
        _isDry = isDry;
        var isHurt = isFighting && character.Hpp < 30;
        var gotHurt = isHurt && !_isHurt;
        _isHurt = isHurt;

        Character fallen = null;
        foreach (var member in members)
        {
            if (!member.IsDead)
                _down.Remove(member.Id);
            else if (_down.Add(member.Id))
                fallen = member;
        }

        if (!hasPlayer)
            return;

        var type = team.IsParty ? ChatType.Party : ChatType.Raid;
        var role = bot.Party.Role(character);
        if (fallen != null)
            Remark(team, type, BotPartyMoment.MemberDown, fallen.Name, 60, now);
        else if (gotHurt)
            Remark(team, type, BotPartyMoment.LowHealth, null, role == BotRole.Healer ? 15 : 45, now);
        else if (ranDry)
            Remark(team, type, BotPartyMoment.LowMana, null, 60, now);
        else if (role == BotRole.Healer && isFighting && members.Find(member => !member.IsDead && member.Hpp < 35) is { } patient)
            Remark(team, type, BotPartyMoment.PatientLow, patient.Name, 12, now);
        else if (hasWon)
            Remark(team, type, BotPartyMoment.FightWon, null, 35, now);
        else if (hasStarted)
            Remark(team, type, BotPartyMoment.Pull, null, role == BotRole.Tank ? 20 : 5, now);
        else if (!isFighting)
            Talk(team, type, members, character, now);
    }

    /// <summary>A window to roll for something opened</summary>
    public void Rolls(Character character, DateTime now)
    {
        if (TeamManager.Instance.GetActiveTeamByUnit(character.Id) is { } team && bot.Party.Members(character).Exists(member => !BotManager.IsBot(member)))
            Remark(team, team.IsParty ? ChatType.Party : ChatType.Raid, BotPartyMoment.Roll, null, 25, now);
    }

    private void Remark(Team.Team team, ChatType type, BotPartyMoment moment, string name, int chancePercent, DateTime now)
    {
        if (Random.Shared.Next(100) >= chancePercent * Config.ChatPartyPercent / 100 || (moment != BotPartyMoment.MemberDown && !Claim(s_nextRemark, team.Id, now, s_gap)))
            return;
        bot.Social.Chatter.Remark(now, type, Lines[moment], name);
    }

    private void Talk(Team.Team team, ChatType type, List<Character> members, Character character, DateTime now)
    {
        if (Config.ChatPartyIntervalSeconds <= 0)
            return;

        var interval = Math.Max(30, Config.ChatPartyIntervalSeconds);
        if (s_nextTalk.TryAdd(team.Id, now + TimeSpan.FromSeconds(interval * (0.4 + Random.Shared.NextDouble()))))
            return;
        if (!Claim(s_nextTalk, team.Id, now, BotChatRhythm.Next(interval, 1, Random.Shared)))
            return;

        var ids = members.Select(member => member.Id).Append(character.Id).ToHashSet();
        BotChatter.Converse(now, type, BotManager.Instance.GetBots().Where(other => other.Character is { } one && ids.Contains(one.Id)).ToList(), BotChatLines.World);
    }

    /// <summary>
    /// True for the first of a group that asks after the time is up, which also starts the time again
    /// </summary>
    private static bool Claim(ConcurrentDictionary<uint, DateTime> times, uint teamId, DateTime now, TimeSpan gap)
    {
        if (!times.TryGetValue(teamId, out var next))
            return times.TryAdd(teamId, now + gap);
        return now >= next && times.TryUpdate(teamId, now + gap, next);
    }
}
