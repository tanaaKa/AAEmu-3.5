using System.Numerics;
using AAEmu.Game.Core.Managers.World;
using AAEmu.Game.Core.Packets.C2G;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.NPChar;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Utils;
using AAEmu.Game.Models.Game.Units;
using AAEmu.Game.Models.Game.World;

using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// The decisions about deadly casts that need no game state, so they can be tested on their own
/// </summary>
public static class BotShelterRules
{
    /// <summary>A bot goes this far into a shelter, as a part of its radius</summary>
    private const float InnerPart = 0.5f;

    /// <summary>Whether a skill kills a character no matter how well it is armored</summary>
    /// <param name="fixedDamage">Damage the skill does to everybody</param>
    /// <param name="maxHealth">Health of the character when it is not hurt</param>
    public static bool IsDeadly(int fixedDamage, int maxHealth) => fixedDamage > 0 && fixedDamage >= maxHealth * 2L;

    /// <summary>Whether there is enough time to run out of the reach of a cast</summary>
    /// <param name="distance">How far from the caster the runner is, in meters</param>
    /// <param name="reach">How far the skill reaches, in meters</param>
    /// <param name="castMs">How long the cast takes, in milliseconds</param>
    /// <param name="speed">How fast the runner is, in meters per second</param>
    public static bool CanOutrun(float distance, float reach, int castMs, float speed) => reach - distance <= speed * castMs / 1000f;

    /// <summary>
    /// Where a bot stands in a shelter. It stops on its own side of the middle, so that a group does not pile up in one point.
    /// </summary>
    /// <returns>Null when it stands deep enough inside already</returns>
    public static Vector3? PlaceInside(Vector3 self, Vector3 middle, float radius)
    {
        var inner = radius * InnerPart;
        var off = new Vector2(self.X - middle.X, self.Y - middle.Y);
        var distance = off.Length();
        if (distance <= inner)
            return null;

        // A little further in than needed, the mover stops short of its goal
        off *= inner * 0.6f / distance;
        return new Vector3(middle.X + off.X, middle.Y + off.Y, middle.Z);
    }
}

/// <summary>
/// Brings a bot into the area a friendly NPC protects while an enemy casts something that kills everybody around it,
/// such as the howl of Prince Hieronimus and the ward of his son
/// </summary>
public class BotShelter(Bot bot)
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>How far away a bot notices a deadly cast, in meters</summary>
    private const float CasterRadius = 100f;

    /// <summary>How far a bot runs to a shelter, in meters</summary>
    private const float ShelterRadius = 50f;

    private static readonly TimeSpan s_lookInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>A bot stays this long after it saw the cast for the last time, the blow lands at the end of it</summary>
    private static readonly TimeSpan s_stayAfter = TimeSpan.FromMilliseconds(750);

    private static int s_sheltered;

    private DateTime _nextLook;
    private DateTime _dangerUntil;
    private Vector3 _middle;
    private float _radius;

    /// <summary>For /bot info</summary>
    public static string Diagnostics => $"{s_sheltered} times in a shelter from a deadly cast";

    /// <summary>
    /// Runs into a shelter and stays there until the cast is over. Goes before everything else a bot does in a fight.
    /// </summary>
    /// <returns>True while the bot is on its way or waits inside</returns>
    public bool TryShelter(Character character, Unit target, DateTime now)
    {
        try
        {
            if (!Config.DodgeCasts || character.IsDead || bot.Arena.InGame)
                return false;

            if (now >= _nextLook)
            {
                _nextLook = now + s_lookInterval;
                if (IsInDanger(character, target) && FindShelter(character) is { } area)
                {
                    if (now >= _dangerUntil)
                        Interlocked.Increment(ref s_sheltered);
                    _dangerUntil = now + s_stayAfter;
                    _middle = area.Owner.Transform.World.Position;
                    _radius = area.Shape.Value1;
                }
            }

            if (now >= _dangerUntil)
                return false;

            bot.Mover.StopChase();
            if (BotShelterRules.PlaceInside(character.Transform.World.Position, _middle, _radius) is { } place)
            {
                StopCasting(character);
                bot.Mover.Goto(place);
            }
            else
                bot.Mover.Stop();
            return true;
        }
        catch (Exception e)
        {
            Logger.Warn(e, $"Bot {bot.Name}: could not look for a shelter");
            return false;
        }
    }

    /// <summary>Breaks off what the bot is casting, it would stand still until the end of it</summary>
    private void StopCasting(Character character)
    {
        var tlId = character.SkillTask?.Skill?.TlId ?? 0;
        var plotTlId = character.ActivePlotState is { IsCasting: true, ActiveSkill: { } script } ? script.TlId : (ushort)0;
        if (tlId == 0 && plotTlId == 0)
            return;

        var objId = character.ObjId;
        // Field order of CSStopCastingPacket
        bot.Send<CSStopCastingPacket>(stream =>
        {
            stream.Write(tlId);
            stream.Write(plotTlId);
            stream.WriteBc(objId);
        });
    }

    private static bool IsInDanger(Character character, Unit target)
    {
        if (IsCastingDeath(target, character))
            return true;

        // In a dungeon the bot can be busy with a helper of the boss or with a heal
        return character.ParentWorld?.DungeonInstance != null &&
               WorldManager.GetAround<Npc>(character, CasterRadius).Exists(npc => npc.IsInBattle && IsCastingDeath(npc, character));
    }

    private static bool IsCastingDeath(Unit unit, Character character)
    {
        if (unit is not Npc { IsDead: false } || BotTactics.EnemyCast(unit, out _) is not { } cast || !character.CanAttack(unit))
            return false;

        return cast.TargetSelection == SkillTargetSelection.Source && cast.TargetAreaRadius >= character.GetDistanceTo(unit) &&
               BotShelterRules.IsDeadly(BotSkillFacts.Of(cast).FixedDamage, character.MaxHp);
    }

    /// <summary>The nearest area in which an NPC protects the bot</summary>
    private static AreaTrigger FindShelter(Character character)
    {
        return WorldManager.GetAround<Doodad>(character, ShelterRadius)
            .SelectMany(doodad => AreaTriggerManager.Instance.GetAreaTriggersOf(doodad))
            .Where(area => area is { TargetRelation: SkillTargetRelation.Friendly, InsideBuffTemplate: not null, Caster: Npc, Owner: not null, Shape.Value1: > 0f } &&
                           SkillTargetingUtil.IsRelationValid(SkillTargetRelation.Friendly, area.Caster, character))
            .MinBy(area => character.GetDistanceTo(area.Owner));
    }
}
