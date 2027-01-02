using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Units;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Who attacks people of its own side and who hunts the wanted, kept apart from the game so it can be tested
/// </summary>
public static class BotOutlawRules
{
    /// <summary>
    /// Whether a bot is one of those that assault and murder people of their own side
    /// </summary>
    public static bool IsOutlaw(string botName, int percent)
    {
        return BotGrowthRules.Lot(botName, 14) < percent;
    }

    /// <summary>
    /// Whether a bot is one of those that go after the wanted. An outlaw is never one of them.
    /// </summary>
    public static bool IsHunter(string botName, int hunterPercent, int outlawPercent)
    {
        return !IsOutlaw(botName, outlawPercent) && BotGrowthRules.Lot(botName, 15) < hunterPercent;
    }

    /// <summary>
    /// Whether somebody of the same side makes a victim for an outlaw
    /// </summary>
    /// <param name="levelsAbove">How many levels the victim is above the outlaw</param>
    /// <param name="isOutlaw">Hitting somebody who is wanted or flagged is no crime</param>
    /// <param name="zone">Conflict state of the zone the victim stands in</param>
    /// <param name="protectedByZone">The zone belongs to the victim's side</param>
    public static bool IsVictim(bool isBot, bool attackPlayers, int levelsAbove, int maxLevelsBelow, bool isOutlaw, BotPvpZone zone, bool protectedByZone)
    {
        if (!isBot && !attackPlayers)
            return false;

        return !isOutlaw && !protectedByZone && zone != BotPvpZone.Peace && levelsAbove <= 1 && -levelsAbove <= maxLevelsBelow;
    }

    /// <summary>
    /// Whether a hunter goes after somebody of its own side
    /// </summary>
    public static bool IsQuarry(bool isWanted, bool isBot, bool huntPlayers, int levelsAbove, int maxLevelsAbove)
    {
        return isWanted && (isBot || huntPlayers) && levelsAbove <= maxLevelsAbove;
    }
}

/// <summary>
/// Fights between bots of one side. A few bots assault and murder others in the contested zones, which leaves
/// bloodstains for witnesses to report. Other bots go after the wanted, and a wanted bot that is killed is arrested.
/// The attack on the own side is only switched on while such a fight lasts, and never with a player close by
/// who could be hit by accident.
/// </summary>
public class BotOutlaw(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();

    private const float BystanderRadius = 25f;

    private static readonly TimeSpan s_scanInterval = TimeSpan.FromSeconds(5);
    private static int s_assaults;
    private static int s_hunts;
    private static int s_resisted;
    private static int s_calledOff;

    private uint _foeObjId;
    private uint _startedObjId;
    private DateTime _nextScan;
    private DateTime _nextCrime;
    private DateTime _nextBystanderLook;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>For the bot list</summary>
    public static string Diagnostics =>
        $"{s_assaults} attacks on bots of the same side, {s_hunts} hunts for the wanted, {s_resisted} resisted arrest, {s_calledOff} called off with a player near";

    /// <summary>Somebody of its own side the bot attacked first, 0 for nobody</summary>
    public uint StartedOn => _startedObjId;

    /// <summary>Forgets who the bot was after</summary>
    public void Reset()
    {
        _foeObjId = 0;
        _startedObjId = 0;
    }

    /// <summary>
    /// Switches the attack on the own side off again as soon as the fight it was meant for is over
    /// </summary>
    public void KeepPeace(Character character, Unit target)
    {
        if (!character.ForceAttack || (target != null && target.ObjId == _foeObjId))
            return;

        _foeObjId = 0;
        _startedObjId = 0;
        SetForceAttack(false);
    }

    /// <summary>
    /// False when a player came so close that the fight could hit them
    /// </summary>
    public bool MayKeep(Character character, Unit target, DateTime now)
    {
        if (target.ObjId != _foeObjId || now < _nextBystanderLook)
            return true;

        _nextBystanderLook = now + TimeSpan.FromSeconds(1);
        if (!HasBystander(character, target))
            return true;

        Interlocked.Increment(ref s_calledOff);
        return false;
    }

    /// <summary>
    /// Somebody of the bot's own side to fight, or null, which is the usual case
    /// </summary>
    /// <param name="free">The bot is on its own and has nothing better to do</param>
    public Character FindFoe(Character character, bool free, DateTime now)
    {
        if (!Config.Justice || now < _nextScan || character.IsInDuel || character.ParentWorld?.Id != WorldManager.DefaultInstanceId)
            return null;
        _nextScan = now + s_scanInterval;

        try
        {
            if (IsWanted(character))
            {
                var hunter = character.IsInBattle ? Nearest(character, character.IsActivelyHostile) : null;
                return Attack(character, hunter, now) != null ? Count(ref s_resisted, hunter) : FindVictim(character, free, now);
            }

            if (Config.HuntWanted && free && character.Hpp >= Config.PvpMinHealthPercent
                && BotOutlawRules.IsHunter(bot.Name, Config.HunterPercent, Config.OutlawPercent))
            {
                var quarry = Nearest(character, other => !BotPvp.IsLeftAlone(other) && BotOutlawRules.IsQuarry(IsWanted(other), BotManager.IsBot(other), Config.HuntWantedPlayers,
                    other.Level - character.Level, Config.PvpAssistMaxLevelsAbove));
                if (Attack(character, quarry, now) != null)
                {
                    _startedObjId = quarry.ObjId;
                    return Count(ref s_hunts, quarry);
                }
            }

            return FindVictim(character, free, now);
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name} had trouble picking a fight on its own side");
            return null;
        }
    }

    private Character FindVictim(Character character, bool free, DateTime now)
    {
        if (!free || now < _nextCrime || character.Level < Config.OutlawMinLevel || character.Hpp < Config.PvpMinHealthPercent
            || !BotOutlawRules.IsOutlaw(bot.Name, Config.OutlawPercent))
            return null;

        if (_nextCrime == default)
        {
            // Not all outlaws at once after a server start
            PlanNextCrime(now);
            return null;
        }

        var victim = Nearest(character, other =>
        {
            BotPvp.ReadZone(character, other, out var zone, out var isProtected, out _);
            return !BotPvp.IsLeftAlone(other) && BotOutlawRules.IsVictim(BotManager.IsBot(other), Config.OutlawsAttackPlayers, other.Level - character.Level,
                Config.PvpMaxLevelsBelow, other.IsOutlaw, zone, isProtected);
        });
        if (Attack(character, victim, now) == null)
            return null;

        _startedObjId = victim.ObjId;
        PlanNextCrime(now);
        Logger.Info($"Bot {bot.Name} attacks {victim.Name} of its own side");
        return Count(ref s_assaults, victim);
    }

    private void PlanNextCrime(DateTime now)
    {
        var minutes = Math.Max(1, Config.OutlawPauseMinutes);
        _nextCrime = now + TimeSpan.FromMinutes(minutes * (0.5 + Random.Shared.NextDouble()));
    }

    /// <summary>
    /// The closest character of the bot's own side that fits
    /// </summary>
    private static Character Nearest(Character character, Func<Character, bool> fits)
    {
        return WorldManager.GetAround<Character>(character, Config.PvpRadius)
            .Where(other => other != null && other.ObjId != 0 && other.ObjId != character.ObjId && !other.IsDead && other.Hp > 0 && !other.IsInDuel
                            && other.Transform.InstanceId == character.Transform.InstanceId
                            && character.GetRelationStateTo(other) == RelationState.Friendly
                            && character.CanSeeTarget(other) && !TeamManager.Instance.AreTeamMembers(character.Id, other.Id) && fits(other))
            .MinBy(other => character.GetDistanceTo(other));
    }

    /// <summary>
    /// Gets ready to fight somebody of the own side
    /// </summary>
    /// <returns>Null when there is nobody, a player is too close or the game does not allow it</returns>
    private Character Attack(Character character, Character foe, DateTime now)
    {
        if (foe == null || HasBystander(character, foe))
            return null;

        SetForceAttack(true);
        if (!character.CanAttack(foe))
        {
            SetForceAttack(false);
            return null;
        }

        _foeObjId = foe.ObjId;
        _nextBystanderLook = now + TimeSpan.FromSeconds(1);
        return foe;
    }

    private static bool HasBystander(Character character, Unit foe)
    {
        return !Config.OutlawsAttackPlayers && WorldManager.GetAround<Character>(character, BystanderRadius)
            .Any(other => other != null && other.ObjId != character.ObjId && other.ObjId != foe.ObjId && !BotManager.IsBot(other)
                          && character.GetRelationStateTo(other) == RelationState.Friendly);
    }

    private static bool IsWanted(Character character)
    {
        return character.Buffs.CheckBuffTag((uint)BuffConstants.TagWanted) && character.IsOutlaw;
    }

    private static Character Count(ref int counter, Character foe)
    {
        Interlocked.Increment(ref counter);
        return foe;
    }

    private void SetForceAttack(bool on)
    {
        bot.Send<CSSetForceAttackPacket>(stream => stream.Write(on));
    }
}
