using System.Numerics;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Char;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;
using NLog;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Three skill trees that work together, and what they make of a bot
/// </summary>
/// <param name="Role">What the bot does in a party</param>
/// <param name="Main">The tree it starts with</param>
/// <param name="Second">The tree it takes at level 5, the one its role needs most</param>
/// <param name="Third">The tree it takes at level 10</param>
/// <param name="Weight">How common it is among the bots with the same main tree</param>
public sealed record BotBuild(BotRole Role, AbilityType Main, AbilityType Second, AbilityType Third, int Weight);

/// <summary>
/// A class of the game, three skill trees with a name of their own
/// </summary>
/// <param name="Name">What the game and its players call it</param>
/// <param name="Role">What it does in a party</param>
/// <param name="First">The tree it does its work with</param>
/// <param name="Second">The tree that gets the most points after that</param>
/// <param name="Weight">How common it is among the bots with the same main tree</param>
public sealed record BotClass(string Name, BotRole Role, AbilityType First, AbilityType Second, AbilityType Third, int Weight);

/// <summary>What a heal is good for</summary>
public enum BotHealKind
{
    /// <summary>For whoever needs it most</summary>
    Direct,

    /// <summary>Works over some seconds, so it is not cast on somebody who still has it</summary>
    OverTime,

    /// <summary>Reaches everybody around the caster, for when several are hurt</summary>
    Area,

    /// <summary>Instant and with a long cooldown, kept for somebody who is about to die</summary>
    Emergency,

    /// <summary>Only ever heals the caster</summary>
    Own
}

/// <summary>Somebody a healer looks at</summary>
/// <param name="Health">Health in percent</param>
/// <param name="Distance">Meters to the healer, 0 for the healer itself</param>
/// <param name="HasBuff">The heal over time that is about to be cast is still on them</param>
public readonly record struct BotHealState(int Health, float Distance, bool Dead, BotRole Role, bool HasBuff);

/// <summary>A skill or a passive that a bot could spend a point on</summary>
/// <param name="Needs">Level of the tree for a skill, points spent in the tree for a passive</param>
/// <param name="Useful">False for a skill the bot never casts</param>
/// <param name="HoldsAggro">A passive that keeps mobs on its owner, a tank learns it as early as it can</param>
/// <param name="FromLevel">Level a character needs for a passive</param>
/// <param name="Worth">How early the bot learns it</param>
public readonly record struct BotLesson(uint Id, AbilityType Tree, bool Passive, int Needs, bool Useful = true, bool HoldsAggro = false, int FromLevel = 0,
    BotWorth Worth = BotWorth.Good);

/// <summary>
/// Which skill trees go together, what a bot learns first and whom it heals. No game state is needed, so all of it can be tested.
/// </summary>
public static class BotBuildRules
{
    /// <summary>Below this health in percent somebody gets the heal that is kept for emergencies</summary>
    public const int EmergencyHealth = 45;

    /// <summary>A tank counts as this much more hurt than it is, because the next hit goes to it as well</summary>
    public const int TankFirst = 10;

    // The classes the guides of wiki.aa-classic.com name for each kind of player, checked on 2026-12-26.
    // The wiki has no guide for tanks. Its Defense page pairs that tree with Battlerage, Witchcraft, Auramancy and Vitalism.
    private static readonly BotClass[] s_classes =
    [
        new("Darkrunner", BotRole.Damage, AbilityType.Fight, AbilityType.Vocation, AbilityType.Will, 45),
        new("Blade Dancer", BotRole.Damage, AbilityType.Fight, AbilityType.Romance, AbilityType.Vocation, 15),
        new("Herald", BotRole.Damage, AbilityType.Fight, AbilityType.Romance, AbilityType.Will, 10),
        new("Hex Warden", BotRole.Damage, AbilityType.Fight, AbilityType.Illusion, AbilityType.Will, 12),
        new("Bloodreaver", BotRole.Damage, AbilityType.Fight, AbilityType.Death, AbilityType.Will, 12),

        new("Primeval", BotRole.Damage, AbilityType.Wild, AbilityType.Vocation, AbilityType.Will, 50),
        new("Ebonsong", BotRole.Damage, AbilityType.Wild, AbilityType.Romance, AbilityType.Vocation, 25),
        new("Stone Arrow", BotRole.Damage, AbilityType.Wild, AbilityType.Vocation, AbilityType.Adamant, 12),
        new("Bastion", BotRole.Damage, AbilityType.Wild, AbilityType.Adamant, AbilityType.Will, 13),

        new("Enigmatist", BotRole.Damage, AbilityType.Magic, AbilityType.Vocation, AbilityType.Will, 30),
        new("Revenant", BotRole.Damage, AbilityType.Magic, AbilityType.Death, AbilityType.Will, 25),
        new("Spellsong", BotRole.Damage, AbilityType.Magic, AbilityType.Romance, AbilityType.Will, 20),
        new("Spellsinger", BotRole.Damage, AbilityType.Magic, AbilityType.Romance, AbilityType.Vocation, 10),
        new("Daggerspell", BotRole.Damage, AbilityType.Magic, AbilityType.Vocation, AbilityType.Illusion, 15),

        new("Cleric", BotRole.Healer, AbilityType.Love, AbilityType.Romance, AbilityType.Will, 45),
        new("Hierophant", BotRole.Healer, AbilityType.Love, AbilityType.Illusion, AbilityType.Will, 20),
        new("Templar", BotRole.Healer, AbilityType.Love, AbilityType.Adamant, AbilityType.Will, 20),
        new("Soothsayer", BotRole.Healer, AbilityType.Love, AbilityType.Vocation, AbilityType.Will, 15),

        new("Abolisher", BotRole.Tank, AbilityType.Adamant, AbilityType.Fight, AbilityType.Will, 20),
        new("Dreambreaker", BotRole.Tank, AbilityType.Adamant, AbilityType.Illusion, AbilityType.Will, 5),
        new("Templar", BotRole.Tank, AbilityType.Adamant, AbilityType.Love, AbilityType.Will, 8)
    ];

    private static readonly BotBuild[] s_builds = s_classes.SelectMany(BuildsOf).ToArray();

    // How many of a hundred new bots start with a tree. With the classes above about one in five is a tank and one in five a healer.
    private static readonly (AbilityType Tree, int Weight)[] s_mains =
    [
        (AbilityType.Fight, 25), (AbilityType.Adamant, 16), (AbilityType.Love, 20), (AbilityType.Wild, 16), (AbilityType.Magic, 15),
        (AbilityType.Vocation, 4), (AbilityType.Death, 4)
    ];

    public static IReadOnlyList<BotClass> Classes => s_classes;

    public static IReadOnlyList<BotBuild> Builds => s_builds;

    /// <summary>
    /// The ways to become a class. It can start with any of its trees, as long as its role stays the same,
    /// and then takes the tree it does its work with.
    /// </summary>
    private static IEnumerable<BotBuild> BuildsOf(BotClass kind)
    {
        AbilityType[] trees = [kind.First, kind.Second, kind.Third];
        foreach (var main in trees)
        {
            var others = trees.Where(tree => tree != main).ToArray();
            if (BotPartyRules.PickRole([main, others[0], others[1]]) == kind.Role)
                yield return new BotBuild(kind.Role, main, others[0], others[1], kind.Weight);
        }
    }

    /// <summary>
    /// The class three trees make, in whatever order they are
    /// </summary>
    /// <returns>Null for fewer trees and for classes no guide recommends</returns>
    public static BotClass ClassOf(IReadOnlyList<AbilityType> trees)
    {
        if (trees.Count != 3)
            return null;

        var fitting = s_classes.Where(kind => trees.Contains(kind.First) && trees.Contains(kind.Second) && trees.Contains(kind.Third)).ToList();
        return fitting.Count < 2 ? fitting.FirstOrDefault() : fitting.Find(kind => kind.Role == BotPartyRules.PickRole(trees)) ?? fitting[0];
    }

    /// <summary>
    /// How a bot with some trees fights
    /// </summary>
    /// <param name="trees">The trees it has, the main one first</param>
    public static BotStyle StyleOf(IReadOnlyList<AbilityType> trees)
    {
        if (trees.Count == 0)
            return BotStyle.None;

        return BotPartyRules.PickRole(trees) switch
        {
            BotRole.Tank => BotStyle.Tank,
            BotRole.Healer => BotStyle.Healer,
            _ => RoleTree(BotRole.Damage, trees) switch
            {
                AbilityType.Fight or AbilityType.Vocation or AbilityType.Adamant => BotStyle.Melee,
                AbilityType.Wild => BotStyle.Archer,
                _ => BotStyle.Mage
            }
        };
    }

    /// <summary>What a role is called in the log</summary>
    public static string NameOf(BotRole role) => role == BotRole.Damage ? "damage dealer" : role.ToString().ToLowerInvariant();

    /// <summary>The first tree of a new bot</summary>
    /// <param name="lot">A number from 0 to 99</param>
    public static AbilityType PickMain(int lot)
    {
        foreach (var (tree, weight) in s_mains)
        {
            if (lot < weight)
                return tree;
            lot -= weight;
        }

        return s_mains[0].Tree;
    }

    /// <summary>
    /// The build for a bot. One that has most of its trees already comes first, among equals the lot decides.
    /// </summary>
    /// <param name="trees">The trees the bot has, the main one first</param>
    /// <param name="lot">A number from 0 to 99, always the same for one bot</param>
    /// <returns>Null for a main tree without a build</returns>
    public static BotBuild PickBuild(IReadOnlyList<AbilityType> trees, int lot)
    {
        if (trees.Count == 0)
            return null;

        var fitting = s_builds.Where(build => build.Main == trees[0])
            .GroupBy(build => trees.Skip(1).Count(tree => tree == build.Second || tree == build.Third))
            .OrderByDescending(group => group.Key).FirstOrDefault()?.ToList();
        if (fitting == null)
            return null;

        var left = Math.Clamp(lot, 0, 99) * fitting.Sum(build => build.Weight) / 100;
        foreach (var build in fitting)
        {
            if (left < build.Weight)
                return build;
            left -= build.Weight;
        }

        return fitting[^1];
    }

    /// <summary>
    /// Whether the trees of a bot work together as they are
    /// </summary>
    /// <param name="trees">The trees the bot has, the main one first</param>
    /// <param name="wanted">How many trees a character of its level has</param>
    public static bool IsSound(IReadOnlyList<AbilityType> trees, int wanted)
    {
        if (trees.Count < wanted)
            return false;
        return trees.Count < 2 || s_builds.Any(build => build.Main == trees[0] && trees.Skip(1).All(tree => tree == build.Second || tree == build.Third));
    }

    /// <summary>
    /// The trees that go and the ones that come to make a build out of what a bot has
    /// </summary>
    /// <returns>One pair for each change, the old tree is None where a place is still free</returns>
    public static List<(AbilityType Old, AbilityType New)> Changes(IReadOnlyList<AbilityType> trees, BotBuild build, int wanted)
    {
        var target = new[] { build.Second, build.Third }.Take(Math.Max(0, wanted - 1)).ToList();
        var leaving = new Queue<AbilityType>(trees.Skip(1).Where(tree => !target.Contains(tree)));
        return target.Where(tree => !trees.Contains(tree)).Select(tree => (leaving.TryDequeue(out var old) ? old : AbilityType.None, tree)).ToList();
    }

    /// <summary>
    /// A swap of one tree that leaves the bot with another build that works and with the role it has
    /// </summary>
    /// <returns>False when no build is only one tree away</returns>
    public static bool PickSwap(IReadOnlyList<AbilityType> trees, int roll, out AbilityType leaving, out AbilityType coming)
    {
        leaving = coming = AbilityType.None;
        if (trees.Count < 3)
            return false;

        var role = BotPartyRules.PickRole(trees);
        var changes = s_builds.Where(build => build.Main == trees[0] && build.Role == role).Select(build => Changes(trees, build, 3)).Where(change => change.Count == 1).ToList();
        if (changes.Count == 0)
            return false;

        (leaving, coming) = changes[(int)((uint)roll % (uint)changes.Count)][0];
        return true;
    }

    /// <summary>The tree a bot of a role does its work with and puts its points in first</summary>
    public static AbilityType RoleTree(BotRole role, IReadOnlyList<AbilityType> trees)
    {
        var wanted = role switch
        {
            BotRole.Healer => AbilityType.Love,
            BotRole.Tank => AbilityType.Adamant,
            _ => trees.FirstOrDefault(tree => tree is AbilityType.Fight or AbilityType.Wild or AbilityType.Magic, AbilityType.None)
        };
        return trees.Contains(wanted) ? wanted : trees.Count > 0 ? trees[0] : AbilityType.None;
    }

    /// <summary>
    /// The tree whose plain attack a bot uses while everything else cools down. Three trees have none.
    /// </summary>
    public static AbilityType FillerTree(BotRole role, IReadOnlyList<AbilityType> trees)
    {
        var first = RoleTree(role, trees);
        return HasFiller(first) ? first : trees.FirstOrDefault(HasFiller, first);
    }

    private static bool HasFiller(AbilityType tree) => tree is not (AbilityType.Adamant or AbilityType.Will or AbilityType.Illusion);

    /// <summary>
    /// What a bot knows once it has spent its points. First comes what each of its trees is taken for, then what is missing
    /// for the best passives, then what is left by its worth. Skills the bot never casts are not learned.
    /// </summary>
    /// <param name="lessons">Everything its trees offer</param>
    /// <param name="treeLevels">The level of each tree</param>
    /// <param name="points">How many points it has in all</param>
    /// <returns>In the order they are learned</returns>
    public static List<BotLesson> Plan(BotRole role, IReadOnlyList<AbilityType> trees, IReadOnlyCollection<BotLesson> lessons,
        IReadOnlyDictionary<AbilityType, int> treeLevels, int points)
    {
        var first = RoleTree(role, trees);
        var kind = ClassOf(trees);
        var order = trees.OrderBy(tree => tree == first ? 0 : tree == kind?.Second ? 1 : 2).ToList();
        var open = lessons
            .Where(lesson => lesson.Useful && order.Contains(lesson.Tree) && (lesson.Passive || treeLevels.GetValueOrDefault(lesson.Tree) >= lesson.Needs))
            .Select(lesson => lesson.HoldsAggro && role == BotRole.Tank ? lesson with { Worth = BotWorth.Core } : lesson)
            .OrderBy(lesson => order.IndexOf(lesson.Tree)).ThenBy(lesson => lesson.Worth).ThenBy(lesson => lesson.Passive)
            .ThenBy(lesson => lesson.Needs).ThenBy(lesson => lesson.Id).ToList();

        var plan = new List<BotLesson>();
        var spent = order.ToDictionary(tree => tree, _ => 0);
        while (plan.Count < points)
        {
            var next = NextLesson(order, open, spent, points - plan.Count);
            if (next < 0)
                break;

            plan.Add(open[next]);
            spent[open[next].Tree]++;
            open.RemoveAt(next);
        }

        return plan;
    }

    /// <returns>Index into <paramref name="open"/>, -1 when there is nothing left to learn</returns>
    private static int NextLesson(List<AbilityType> order, List<BotLesson> open, Dictionary<AbilityType, int> spent, int points)
    {
        var next = open.FindIndex(lesson => lesson.Worth == BotWorth.Core && CanLearn(lesson, spent));
        if (next >= 0)
            return next;

        // A tree whose best passive the points are enough for is filled up to it
        foreach (var tree in order)
        {
            var goals = open.Where(lesson => lesson.Tree == tree && lesson is { Passive: true, Worth: BotWorth.Core }).Select(lesson => lesson.Needs).ToList();
            if (goals.Count == 0 || goals.Min() - spent[tree] >= points || !Reaches(open, tree, spent[tree], goals.Min()))
                continue;

            next = open.FindIndex(lesson => lesson.Tree == tree && CanLearn(lesson, spent));
            if (next >= 0)
                return next;
        }

        foreach (var worth in new[] { BotWorth.Good, BotWorth.Nice, BotWorth.Filler })
        {
            next = open.FindIndex(lesson => lesson.Worth == worth && CanLearn(lesson, spent));
            if (next >= 0)
                return next;
        }

        return -1;
    }

    private static bool CanLearn(BotLesson lesson, Dictionary<AbilityType, int> spent) => !lesson.Passive || spent[lesson.Tree] >= lesson.Needs;

    /// <summary>Whether a tree offers enough at its level to spend so many points in it</summary>
    private static bool Reaches(List<BotLesson> open, AbilityType tree, int spent, int needed)
    {
        spent += open.Count(lesson => lesson.Tree == tree && !lesson.Passive);
        foreach (var passive in open.Where(lesson => lesson.Tree == tree && lesson.Passive).OrderBy(lesson => lesson.Needs))
        {
            if (spent >= needed || passive.Needs > spent)
                break;
            spent++;
        }

        return spent >= needed;
    }

    /// <summary>
    /// Whom a heal goes to
    /// </summary>
    /// <param name="people">The healer itself first, then the others in its party</param>
    /// <param name="selfBelow">Health in percent below which the healer heals itself</param>
    /// <param name="othersBelow">Health in percent below which it heals somebody else</param>
    /// <param name="range">How far the heal reaches, in meters</param>
    /// <returns>Index into <paramref name="people"/>, -1 when nobody needs this heal</returns>
    public static int PickHeal(BotHealKind kind, IReadOnlyList<BotHealState> people, int selfBelow, int othersBelow, float range)
    {
        var best = -1;
        var bestHealth = int.MaxValue;
        var hurt = 0;
        for (var i = 0; i < people.Count; i++)
        {
            var person = people[i];
            if (person.Dead || (i > 0 && (kind == BotHealKind.Own || person.Distance > range)))
                continue;

            var health = person.Health - (person.Role == BotRole.Tank && person.Health < 100 ? TankFirst : 0);
            if (health >= (i == 0 ? selfBelow : othersBelow))
                continue;

            hurt++;
            if (kind == BotHealKind.Emergency && person.Health >= EmergencyHealth)
                continue;
            if (kind == BotHealKind.OverTime && person.HasBuff)
                continue;
            if (health >= bestHealth)
                continue;

            best = i;
            bestHealth = health;
        }

        if (kind != BotHealKind.Area)
            return best;

        // Cast on the healer itself and reaches everybody around it. On its own it needs nobody else to be hurt.
        return hurt >= Math.Min(2, people.Count) ? 0 : -1;
    }

    /// <summary>
    /// Whether a hurt bot in a party goes to its healer. Tanks and healers stay where they are, the mobs would only come along.
    /// </summary>
    /// <param name="healerDistance">Meters to the nearest healer, less than 0 when there is none</param>
    public static bool ShouldFallBack(BotRole role, float healerDistance, float near, float far)
    {
        return role == BotRole.Damage && healerDistance >= near && healerDistance <= far;
    }

    /// <summary>
    /// The place next to a healer on the side away from the enemies
    /// </summary>
    public static Vector3 BehindHealer(Vector3 healer, IReadOnlyList<Vector3> threats, float distance)
    {
        if (threats is not { Count: > 0 })
            return healer;

        var x = healer.X - threats.Average(threat => threat.X);
        var y = healer.Y - threats.Average(threat => threat.Y);
        var length = MathF.Sqrt(x * x + y * y);
        return length < 0.01f ? healer : new Vector3(healer.X + x / length * distance, healer.Y + y / length * distance, healer.Z);
    }

    /// <summary>
    /// Whether a way leads close to a mob that has not noticed the bot yet. Walking away from one the bot stands next to is fine.
    /// </summary>
    public static bool LeadsToDanger(Vector3 from, Vector3 to, IReadOnlyList<Vector3> dangers, float radius)
    {
        if (dangers == null)
            return false;

        var wayX = to.X - from.X;
        var wayY = to.Y - from.Y;
        var lengthSquared = wayX * wayX + wayY * wayY;
        foreach (var danger in dangers)
        {
            var x = danger.X - from.X;
            var y = danger.Y - from.Y;
            var part = lengthSquared > 0f ? Math.Clamp((x * wayX + y * wayY) / lengthSquared, 0f, 1f) : 0f;
            var nearest = MathF.Sqrt((x - part * wayX) * (x - part * wayX) + (y - part * wayY) * (y - part * wayY));
            if (nearest < radius && nearest < MathF.Sqrt(x * x + y * y) - 1f)
                return true;
        }

        return false;
    }
}

/// <summary>
/// Gives bots skill trees that make a tank, a healer or a damage dealer out of them, see <see cref="BotBuildRules"/>
/// </summary>
public static class BotBuilds
{
    private static Logger Logger { get; } = LogManager.GetCurrentClassLogger();
    private static BotsConfig Config => AppConfiguration.Instance.Bots;

    /// <summary>What the lot that picks a build is for, see <see cref="BotGrowthRules.Lot"/></summary>
    private const int BuildLot = 11;

    private static int s_aligned;
    private static int s_relearned;
    private static List<(BotLesson Lesson, BotPassiveRule Rule)> s_passives;

    /// <summary>For /bot info</summary>
    public static string Diagnostics
    {
        get
        {
            var online = BotManager.Instance.GetBots().Where(bot => bot.IsOnline && bot.Character != null).ToList();
            var roles = online.GroupBy(bot => bot.Party.Role(bot.Character)).ToDictionary(group => group.Key, group => group.Count());
            var classes = online.Select(bot => BotBuildRules.ClassOf(TreesOf(bot.Character))?.Name).Where(name => name != null)
                .GroupBy(name => name).OrderByDescending(group => group.Count()).Take(3).Select(group => $"{group.Count()} {group.Key}");
            return $"{roles.GetValueOrDefault(BotRole.Tank)} tanks, {roles.GetValueOrDefault(BotRole.Healer)} healers and "
                + $"{roles.GetValueOrDefault(BotRole.Damage)} damage dealers online, most of them {string.Join(", ", classes)}. "
                + $"{s_aligned} bots got other skill trees, {s_relearned} spent their points anew";
        }
    }

    /// <summary>The class of a character, or its trees when they are not one a guide names</summary>
    public static string ClassName(Character character)
    {
        return BotBuildRules.ClassOf(TreesOf(character))?.Name ?? $"{character.Ability1}/{character.Ability2}/{character.Ability3}";
    }

    public static void CountRelearned() => Interlocked.Increment(ref s_relearned);

    /// <summary>The trees of a character, the main one first</summary>
    public static List<AbilityType> TreesOf(Character character)
    {
        return new[] { character.Ability1, character.Ability2, character.Ability3 }.Where(tree => tree is not (AbilityType.None or AbilityType.General)).ToList();
    }

    /// <summary>True when the trees of a bot do not add up to a role, or it is due another one</summary>
    public static bool IsDue(Character character)
    {
        return Config.RoleBuilds && character.Ability1 is not (AbilityType.None or AbilityType.General)
            && !BotBuildRules.IsSound(TreesOf(character), BotLeveler.TreeCount(character.Level));
    }

    /// <summary>
    /// Gives a bot the trees of a build with its main tree. New trees get the level of the main one.
    /// </summary>
    /// <param name="level">The level that decides how many trees it has</param>
    /// <returns>How many trees changed</returns>
    public static int Align(Character character, int level)
    {
        var trees = TreesOf(character);
        var wanted = BotLeveler.TreeCount(level);
        if (!Config.RoleBuilds || BotBuildRules.IsSound(trees, wanted) || BotBuildRules.PickBuild(trees, BotGrowthRules.Lot(character.Name, BuildLot)) is not { } build)
            return 0;

        var changes = BotBuildRules.Changes(trees, build, wanted);
        foreach (var (old, tree) in changes)
        {
            character.Abilities.Swap(old, tree);
            var learned = character.Abilities.Abilities[tree];
            learned.Exp = Math.Max(learned.Exp, character.Abilities.Abilities[character.Ability1].Exp);
        }

        if (changes.Count == 0)
            return 0;

        Interlocked.Increment(ref s_aligned);
        Logger.Info($"Bot {character.Name} is now a {BotBuildRules.NameOf(build.Role)}, {ClassName(character)}");
        return changes.Count;
    }

    /// <summary>
    /// The passives of all trees and what they are worth to a bot
    /// </summary>
    public static IEnumerable<BotLesson> PassivesFor(BotStyle style)
    {
        s_passives ??= SkillManager.Instance.GetPassiveBuffTemplates()
            .Where(template => template.HighAbilityId == 0)
            .Select(template => (new BotLesson(template.Id, template.AbilityId, true, template.ReqPoints, HoldsAggro: RaisesAggro(template.BuffId), FromLevel: template.Level),
                BotRotations.PassiveRule(LocalizationManager.Instance.Get("buffs", "name", template.BuffId)))).ToList();
        return s_passives.Select(passive => passive.Lesson with { Worth = passive.Rule.Worth, Useful = (passive.Rule.For & style) != 0 });
    }

    private static bool RaisesAggro(uint buffId)
    {
        return SkillManager.Instance.GetBuffTemplate(buffId)?.Bonuses.Exists(bonus => bonus.Attribute == UnitAttribute.AggroMul && bonus.Value > 0) == true;
    }

    /// <summary>Whether something a skill puts on its target is on it now</summary>
    public static bool HasBuffOf(BaseUnit unit, SkillTemplate template)
    {
        return BotSkillFacts.Of(template).IsOn(unit);
    }
}
