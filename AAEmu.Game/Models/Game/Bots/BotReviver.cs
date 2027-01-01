using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Faction;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Tasks.Skills;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Has a bot that knows a revive help the dead around it, and tells a dead bot whether help is on the way.
/// </summary>
public class BotReviver(Bot bot)
{
    /// <summary>A bot goes this far to revive somebody, in meters. A dead bot counts on help from as far away.</summary>
    public const float Radius = 40f;

    /// <summary>How long a bot tries to revive the same character</summary>
    private static readonly TimeSpan s_patience = TimeSpan.FromSeconds(25);

    /// <summary>After a try the bot leaves the same character alone for this long</summary>
    private static readonly TimeSpan s_pause = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan s_lookInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan s_retryInterval = TimeSpan.FromSeconds(1);

    /// <summary>Between the end of a cast and the offer some time passes</summary>
    private static readonly TimeSpan s_offerDelay = TimeSpan.FromSeconds(2);

    private readonly Dictionary<uint, DateTime> _pausedUntil = [];
    private Character _dead;
    private DateTime _giveUpAt;
    private DateTime _nextLookAt;
    private DateTime _nextCastAt;
    private DateTime _helpSeenAt;

    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    #region Rules

    /// <summary>
    /// Whether a dead bot takes a revive somebody cast on it. It always takes one from a player.
    /// Low levels are offered a free one by the game itself, which leaves one percent of health among the enemies.
    /// </summary>
    public static bool Accepts(int offeredHealth, bool isLooping, bool fromPlayer)
    {
        return offeredHealth > 1 && (fromPlayer || !isLooping);
    }

    /// <summary>A skill that only works on the dead</summary>
    public static bool IsRevive(SkillTemplate template) => template is { TargetDead: true, TargetAlive: false };

    #endregion

    #region The dead bot

    /// <summary>True while somebody casts a revive on the character, and for a moment afterwards</summary>
    public bool IsHelpComing(Character character, DateTime now)
    {
        if (IsBeingRevived(character, null))
            _helpSeenAt = now;
        return now - _helpSeenAt < s_offerDelay;
    }

    /// <summary>True when a living player of the same side who knows a revive is nearby</summary>
    public static bool HasPlayerWhoRevives(Character character)
    {
        return WorldManager.GetAround<Character>(character, Radius).Exists(other => !BotManager.IsBot(other) && !other.IsDead
            && IsFriend(other, character) && other.Skills.Skills.Values.Any(skill => IsRevive(skill.Template)));
    }

    /// <summary>True when the revive the character was offered last came from a player</summary>
    public static bool IsOfferedByPlayer(Character character)
    {
        return WorldManager.Instance.GetCharacterByObjId(character.ReviveOfferedBy) is { } source && !BotManager.IsBot(source);
    }

    #endregion

    #region The bot that helps

    public void Reset()
    {
        _dead = null;
        _pausedUntil.Clear();
        _nextLookAt = default;
    }

    /// <summary>
    /// Looks for somebody to revive, walks there and casts
    /// </summary>
    /// <param name="template">The revive the bot knows</param>
    /// <param name="inParty">The bot is in a party, whose dead come first and where it does not walk off for strangers</param>
    /// <param name="cast">Casts the skill on the character, false when the game refused</param>
    /// <returns>True while the bot is busy with it</returns>
    public bool Update(Character character, SkillTemplate template, bool inParty, DateTime now, Func<Character, bool> cast)
    {
        var range = MathF.Max(3f, template.MaxRange - 2f);
        if (_dead != null && (now >= _giveUpAt || !NeedsHelp(character, _dead) || character.GetDistanceTo(_dead) > Radius * 1.5f))
            _dead = null;

        if (_dead == null)
        {
            if (now < _nextLookAt)
                return false;
            _nextLookAt = now + s_lookInterval;
            _dead = Find(character, inParty, range, now);
            if (_dead == null)
                return false;
            _giveUpAt = now + s_patience;
            _nextCastAt = default;
            _pausedUntil[_dead.Id] = _giveUpAt + s_pause;
        }

        if (character.SkillTask != null)
            return true;

        if (character.GetDistanceTo(_dead) > range)
        {
            bot.Mover.Goto(_dead.Transform.World.Position);
            return true;
        }

        bot.Mover.Stop();
        if (now < _nextCastAt)
            return true;
        _nextCastAt = now + s_retryInterval;
        if (cast(_dead))
            BotParty.CountRevive();
        return true;
    }

    private Character Find(Character character, bool inParty, float range, DateTime now)
    {
        foreach (var id in _pausedUntil.Where(pause => pause.Value <= now).Select(pause => pause.Key).ToList())
            _pausedUntil.Remove(id);

        bool IsWanted(Character other) => !_pausedUntil.ContainsKey(other.Id) && NeedsHelp(character, other);

        if (Config.PartyRevive && bot.Party.ReviveTarget(character, Radius, IsWanted) is { } member)
            return member;
        if (!Config.ReviveStrangers)
            return null;

        return WorldManager.GetAround<Character>(character, inParty ? range : Radius)
            .Where(other => other.IsDead && IsFriend(character, other) && IsWanted(other))
            .MinBy(other => character.GetDistanceTo(other));
    }

    private static bool NeedsHelp(Character character, Character other)
    {
        return other is { IsDead: true, IsOnline: true, HasFreshReviveOffer: false } && !IsBeingRevived(other, character);
    }

    #endregion

    private static bool IsFriend(Character character, Character other) => character.GetRelationStateTo(other) == RelationState.Friendly;

    private static bool IsBeingRevived(Character dead, Character except)
    {
        return WorldManager.GetAround<Character>(dead, Radius).Exists(other => !ReferenceEquals(other, except)
            && other.SkillTask is CastTask task && IsRevive(task.Skill?.Template) && task.Target?.ObjId == dead.ObjId);
    }
}
