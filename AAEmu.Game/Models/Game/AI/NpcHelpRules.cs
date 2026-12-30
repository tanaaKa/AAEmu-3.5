using System.Numerics;

using AAEmu.Game.Models.Game.NPChar;

namespace AAEmu.Game.Models.Game.AI;

/// <summary>Who may answer an NPC help call (<c>aggro_link_*</c>).</summary>
public static class NpcHelpRules
{
    /// <summary>
    /// Whether the NPC can answer a help call at all: it must accept links, must not ignore an
    /// NPC attacker, and must not be friendly to the attacker.
    /// </summary>
    public static bool CanAnswer(NpcTemplate template, bool attackerIsNpc, bool friendlyToAttacker)
    {
        if (template == null || !template.AcceptAggroLink || friendlyToAttacker)
            return false;

        return !(template.AggroLinkSpecialIgnoreNpcAttacker && attackerIsNpc);
    }

    /// <summary>
    /// Whether a call reaches an NPC that hears this far. A fight that moves away does not take along everybody it
    /// passes, and an NPC that only came to help passes the call on to its own spawned group alone.
    /// </summary>
    /// <param name="listener">Where the NPC stands that may answer</param>
    /// <param name="fightPlace">Where the caller stood when its fight began</param>
    /// <param name="range">How far the NPC hears, in meters</param>
    /// <param name="callerCameToHelp">Whether the caller was called into the fight itself</param>
    /// <param name="sameGroup">Whether both belong to one spawned group</param>
    public static bool Reaches(Vector3 listener, Vector3 fightPlace, float range, bool callerCameToHelp, bool sameGroup)
    {
        if (callerCameToHelp && !sameGroup)
            return false;

        return Vector2.DistanceSquared(new Vector2(listener.X, listener.Y), new Vector2(fightPlace.X, fightPlace.Y)) <= range * range;
    }
}
