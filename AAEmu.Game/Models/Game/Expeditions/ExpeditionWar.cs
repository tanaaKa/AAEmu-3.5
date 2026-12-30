using AAEmu.Game.Models.StaticValues;

namespace AAEmu.Game.Models.Game.Expeditions;

/// <summary>What one member did in a guild war</summary>
public sealed class ExpeditionWarKiller(uint characterId, string name, byte[] abilities)
{
    public uint CharacterId { get; } = characterId;
    public string Name { get; } = name;
    public byte[] Abilities { get; } = abilities;
    public ushort Kills { get; set; }
}

/// <summary>
/// A war between two guilds. The client calls it Dominion.
/// </summary>
public sealed class ExpeditionWar
{
    /// <summary>A guild with fewer kills cannot win</summary>
    public const int KillsToWin = 10;

    private readonly Lock _lock = new();
    private readonly Dictionary<uint, ExpeditionWarKiller> _declarers = [];
    private readonly Dictionary<uint, ExpeditionWarKiller> _defenders = [];
    private readonly HashSet<uint> _fighters = [];

    public uint Id { get; set; }

    /// <summary>Invalid once the guild is gone, because its number can be given to a new guild</summary>
    public FactionsEnum DeclarerId { get; set; }
    public string DeclarerName { get; init; }
    public FactionsEnum DefenderId { get; set; }
    public string DefenderName { get; init; }
    public DateTime DeclaredAt { get; init; }
    public DateTime EndsAt { get; set; }
    public int DeclarerKills { get; set; }
    public int DefenderKills { get; set; }
    public bool IsFinished { get; set; }

    public bool Includes(FactionsEnum expeditionId) => expeditionId != FactionsEnum.Invalid && (DeclarerId == expeditionId || DefenderId == expeditionId);

    public void AddKill(FactionsEnum killersGuild, uint killerId, string killerName, byte[] abilities, uint victimId)
    {
        lock (_lock)
        {
            var isDeclarer = killersGuild == DeclarerId;
            if (isDeclarer)
                DeclarerKills++;
            else
                DefenderKills++;

            var killers = isDeclarer ? _declarers : _defenders;
            if (!killers.TryGetValue(killerId, out var killer))
                killers.Add(killerId, killer = new ExpeditionWarKiller(killerId, killerName, abilities));
            if (killer.Kills < ushort.MaxValue)
                killer.Kills++;
            _fighters.Add(killerId);
            _fighters.Add(victimId);
        }
    }

    public bool HasFought(uint characterId)
    {
        lock (_lock)
            return _fighters.Contains(characterId);
    }

    internal List<ExpeditionWarKiller> GetKillers(FactionsEnum expeditionId)
    {
        lock (_lock)
            return (expeditionId == DeclarerId ? _declarers : _defenders).Values.OrderByDescending(killer => killer.Kills).ToList();
    }

    /// <returns>0 for a draw, 1 when the declarer won and 2 when the defender won</returns>
    public byte Result => GetResult(DeclarerKills, DefenderKills);

    public static byte GetResult(int declarerKills, int defenderKills)
    {
        if (declarerKills == defenderKills || Math.Max(declarerKills, defenderKills) < KillsToWin)
            return 0;
        return declarerKills > defenderKills ? (byte)1 : (byte)2;
    }

    /// <returns>1 for a won war, -1 for a lost one and 0 for a draw</returns>
    public int GetOutcomeFor(FactionsEnum expeditionId) => Result == 0 ? 0 : Result == 1 == (expeditionId == DeclarerId) ? 1 : -1;
}

/// <summary>
/// Score of a war from the side of one of the two guilds
/// </summary>
public sealed class ExpeditionWarScore(ExpeditionWar war, FactionsEnum viewer, DateTime now)
{
    /// <summary>The client always reads this many of the own killers</summary>
    public const int OwnRows = 10;

    private readonly bool _isDeclarer = viewer == war.DeclarerId;

    public long RemainingMs { get; } = Math.Max(0, (long)(war.EndsAt - now).TotalMilliseconds);
    public uint OwnKills => (uint)(_isDeclarer ? war.DeclarerKills : war.DefenderKills);
    public uint EnemyKills => (uint)(_isDeclarer ? war.DefenderKills : war.DeclarerKills);
    public IReadOnlyList<ExpeditionWarKiller> Own { get; } = war.GetKillers(viewer).Take(OwnRows).ToList();
    public IReadOnlyList<ExpeditionWarKiller> Enemy { get; } = war.GetKillers(viewer == war.DeclarerId ? war.DefenderId : war.DeclarerId).Take(OwnRows).ToList();
}
