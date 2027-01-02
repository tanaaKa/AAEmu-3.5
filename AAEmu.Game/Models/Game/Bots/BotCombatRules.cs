using System.Numerics;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>What a bot does about a target that has neighbours</summary>
public enum BotPullStep
{
    /// <summary>Fights the usual way</summary>
    None,

    /// <summary>Walks into reach of its longest attack and no closer</summary>
    Approach,

    /// <summary>Stands where it is and lets the target come</summary>
    Hold
}

/// <summary>
/// The decisions of a fight that need no game state, so they can be tested on their own
/// </summary>
public static class BotCombatRules
{
    private static int s_crowdControls;
    private static int s_breakFrees;
    private static int s_areaFirst;
    private static int s_areaHeld;
    private static int s_pulls;
    private static int s_pullsSkipped;
    private static int s_followUps;
    private static int s_leaps;
    private static int s_groundCasts;

    /// <summary>For /bot info</summary>
    public static string Diagnostics =>
        $"{s_crowdControls} second enemies controlled, {s_breakFrees} times broken free, area attacks first {s_areaFirst} times and " +
        $"held back {s_areaHeld} times, {s_pulls} careful pulls, {s_pullsSkipped} crowded targets left alone, " +
        $"{s_followUps} follow-up casts, {s_leaps} leaps, {s_groundCasts} casts at the ground";

    public static void CountCrowdControl() => Interlocked.Increment(ref s_crowdControls);
    public static void CountBreakFree() => Interlocked.Increment(ref s_breakFrees);
    public static void CountAreaFirst() => Interlocked.Increment(ref s_areaFirst);
    public static void CountAreaHeld() => Interlocked.Increment(ref s_areaHeld);
    public static void CountPull() => Interlocked.Increment(ref s_pulls);
    public static void CountPullSkipped() => Interlocked.Increment(ref s_pullsSkipped);
    public static void CountFollowUp() => Interlocked.Increment(ref s_followUps);
    public static void CountLeap() => Interlocked.Increment(ref s_leaps);
    public static void CountGroundCast() => Interlocked.Increment(ref s_groundCasts);

    /// <summary>Nobody gets two skills out faster than this, in milliseconds. The game data leaves the rest to the animations of the client.</summary>
    public const int ShortestPauseMs = 700;

    /// <summary>
    /// How long a bot waits for its next skill after it used one, in milliseconds
    /// </summary>
    /// <param name="sharedCooldownMs">The global cooldown of the skill</param>
    /// <param name="castMs">Its casting time</param>
    /// <param name="speedPercent">How long a global cooldown takes the character, 100 without any attack speed</param>
    public static float PauseAfter(int sharedCooldownMs, float castMs, float speedPercent)
    {
        return MathF.Max(castMs, Math.Max(sharedCooldownMs, ShortestPauseMs) * speedPercent / 100f);
    }

    /// <summary>
    /// Which of the skills that are ready goes first, lower ones do. What heals, protects or strengthens keeps its place in front of the attacks.
    /// </summary>
    /// <param name="hasCooldown">The skill is not the plain attack of its tree</param>
    /// <param name="followUpIsOpen">Its next part can be cast for a moment</param>
    /// <param name="hitsHarder">The enemy is tripped, frozen or whatever else the skill wants</param>
    public static int AttackRank(BotSkillUse use, bool hasCooldown, bool followUpIsOpen, bool hitsHarder, bool preferArea)
    {
        if (use != BotSkillUse.Song && !BotRotations.IsAttack(use))
            return 0;
        if (hasCooldown && followUpIsOpen)
            return 1;
        if (preferArea && BotRotations.IsArea(use))
            return 2;
        return hasCooldown && hitsHarder ? 3 : 4;
    }

    /// <summary>An area attack that keeps the bot busy for longer than this is a waste on a single enemy, in milliseconds</summary>
    public const int LongestLoneCastMs = 5000;

    /// <summary>Whether an attack is worth the time the bot stands still for it</summary>
    /// <param name="preferArea">Enough enemies are around the bot</param>
    public static bool IsWorthStanding(BotSkillUse use, int castMs, bool preferArea)
    {
        return preferArea || castMs <= LongestLoneCastMs || !BotRotations.IsArea(use);
    }

    /// <summary>Whether a skill is meant for this kind of enemy</summary>
    /// <param name="playersOnly">The skill gets in the way of a party that fights monsters</param>
    /// <param name="enemyIsPlayer">The enemy is a player or another bot</param>
    public static bool SuitsEnemy(bool playersOnly, bool enemyIsPlayer) => !playersOnly || enemyIsPlayer;

    /// <summary>An enemy this close is hit by every skill that strikes around the bot, in meters</summary>
    public const float NearAttackReach = 4f;

    /// <summary>How close an enemy has to be for a skill that strikes around the bot, in meters</summary>
    public static float AreaReach(float radius) => MathF.Max(NearAttackReach, radius - 1f);

    /// <summary>
    /// Whether a bot lets a skill carry it to its enemy. Who shoots from afar only wants to be there when the enemy has come already.
    /// </summary>
    /// <param name="keepsAway">The bot waits for its enemy or gets out of the way of something</param>
    public static bool MayLeap(BotStyle style, bool keepsAway, float distance, float attackRange)
    {
        return !keepsAway && ((style & BotStyle.Ranged) == 0 || distance <= attackRange + 1f);
    }

    /// <summary>
    /// Whether an attack would hit something that is not part of the fight
    /// </summary>
    /// <param name="from">Where the attack starts</param>
    /// <param name="to">Where it ends, the same place for one that hits a circle</param>
    /// <param name="reach">How far to the sides it hits, in meters</param>
    public static bool HitsBystander(Vector3 from, Vector3 to, float reach, IReadOnlyList<Vector3> bystanders)
    {
        var wayX = to.X - from.X;
        var wayY = to.Y - from.Y;
        var lengthSquared = wayX * wayX + wayY * wayY;
        foreach (var bystander in bystanders)
        {
            var x = bystander.X - from.X;
            var y = bystander.Y - from.Y;
            var part = lengthSquared > 0f ? Math.Clamp((x * wayX + y * wayY) / lengthSquared, 0f, 1f) : 0f;
            x -= part * wayX;
            y -= part * wayY;
            if (x * x + y * y <= reach * reach)
                return true;
        }

        return false;
    }

    /// <summary>With enough enemies next to the bot its area attacks come before the others</summary>
    public static bool PreferArea(int enemiesInReach, int minEnemies)
    {
        return minEnemies > 0 && enemiesInReach >= minEnemies;
    }

    /// <summary>Health in percent below which a bot uses what protects it</summary>
    public const int DefendHealth = 75;

    /// <summary>
    /// Whether it is time for a skill that protects the bot. A tank also uses it when several enemies are on it.
    /// </summary>
    public static bool NeedsDefence(BotRole role, int health, int enemiesInReach)
    {
        return health < DefendHealth || (role == BotRole.Tank && enemiesInReach > 1);
    }

    /// <summary>How far away a target looks when its neighbours are counted in, lower is better</summary>
    public static float PullScore(float distance, int adds, float penaltyPerAdd)
    {
        return distance + Math.Max(0, adds) * MathF.Max(0f, penaltyPerAdd);
    }

    /// <summary>A bot on its own leaves a crowded target alone, a party takes it</summary>
    public static bool TooManyAdds(int adds, int maxAdds, bool inParty)
    {
        return !inParty && adds > maxAdds;
    }

    /// <summary>
    /// How a bot takes a target that has neighbours. It opens from as far as it can reach and then waits for the target.
    /// </summary>
    /// <param name="adds">Neighbours of the target that would come along</param>
    /// <param name="engaged">The target is fighting already</param>
    /// <param name="distance">Meters between the bot and the target</param>
    /// <param name="attackRange">Reach of the bot's weapon</param>
    /// <param name="pullRange">Reach of the bot's longest attack skill</param>
    public static BotPullStep PullStep(int adds, bool engaged, float distance, float attackRange, float pullRange)
    {
        // Without something to open with from a distance there is nothing to gain
        if (adds <= 0 || pullRange <= attackRange + 4f)
            return BotPullStep.None;
        if (!engaged)
            return BotPullStep.Approach;
        return distance > attackRange + 1f ? BotPullStep.Hold : BotPullStep.None;
    }
}
