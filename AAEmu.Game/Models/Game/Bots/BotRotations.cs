namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// How a bot uses a skill in a fight
/// </summary>
public enum BotSkillUse
{
    /// <summary>Cast on the enemy the bot is fighting</summary>
    Attack,

    /// <summary>Cast on the bot itself to hit what stands around it, only with the enemy inside that circle</summary>
    AttackNear,

    /// <summary>Cast on the ground the enemy stands on</summary>
    AttackGround,

    /// <summary>Strikes everything on a straight line in front of the bot, which has to face its enemy</summary>
    AttackAhead,

    /// <summary>Takes the bot to an enemy that is out of reach of its weapon and does nothing else</summary>
    CloseIn,

    /// <summary>Cast on the bot itself whenever it is ready during a fight</summary>
    SelfBuff,

    /// <summary>Cast on the bot itself when its health is low</summary>
    SelfHeal,

    /// <summary>
    /// A skill that stays on until it is cast again, such as a song: switched on in a fight and off after it.
    /// Not written in the table, a buff the game data marks as a toggle becomes this by itself.
    /// </summary>
    Toggle,

    /// <summary>Cast by a tank to pull a mob off somebody else in its party</summary>
    Taunt,

    /// <summary>Cast on a dead party member once the fight is over</summary>
    Revive,

    /// <summary>Cast on the bot itself when it is rooted, stunned, asleep or silenced</summary>
    BreakFree,

    /// <summary>Cast on the bot itself once it takes a beating</summary>
    Defend,

    /// <summary>A long buff that works on others as well. Cast between fights on everybody in the party who lacks it.</summary>
    PartyBuff,

    /// <summary>A song that helps everybody around the bot and ends with its next skill, only worth it with others near</summary>
    Song,

    /// <summary>Never used, such as escapes, walls and spells that take all of the mana</summary>
    Avoid
}

/// <summary>
/// How much a bot wants to know a skill or a passive
/// </summary>
public enum BotWorth
{
    /// <summary>What the tree is taken for</summary>
    Core,

    /// <summary>Helps in most fights</summary>
    Good,

    /// <summary>Learned with the points that are left</summary>
    Nice,

    /// <summary>The attack that is used while the others cool down. A bot learns the one of a single tree.</summary>
    Filler
}

/// <summary>
/// How a bot fights, which decides about its weapons, its armor and the skills it has a use for
/// </summary>
[Flags]
public enum BotStyle
{
    None = 0,
    Melee = 1,
    Archer = 2,
    Mage = 4,
    Healer = 8,
    Tank = 16,
    Casters = Mage | Healer,
    Ranged = Archer | Mage | Healer,
    Physical = Melee | Archer | Tank,
    Anybody = Ranged | Physical
}

/// <summary>
/// One line of a skill tree's rotation
/// </summary>
/// <param name="Name">English name of the skill, as the game shows it</param>
/// <param name="Use">How the bot uses it</param>
/// <param name="Priority">Lower is used first when several skills are ready</param>
/// <param name="RecastSeconds">For a self buff: shortest time before it is cast again. Buffs that last half an hour
/// have a cooldown of a few seconds, so the cooldown cannot be what decides.</param>
/// <param name="Heal">For a heal, whom it is for</param>
/// <param name="Worth">How early the bot learns it</param>
/// <param name="Leaps">Takes the bot to its enemy, an archer or a mage only uses it on one that is next to it already</param>
/// <param name="PlayersOnly">Only used on players and other bots, never on monsters</param>
public readonly record struct BotSkillRule(string Name, BotSkillUse Use, int Priority = 50, int RecastSeconds = 25, BotHealKind Heal = BotHealKind.Direct,
    BotWorth Worth = BotWorth.Good, bool Leaps = false, bool PlayersOnly = false);

/// <summary>
/// A passive that is worth more than most, or that only some bots have a use for
/// </summary>
/// <param name="Name">English name of the passive, as the game shows it</param>
/// <param name="For">The bots that learn it, the others never do</param>
public readonly record struct BotPassiveRule(string Name, BotWorth Worth, BotStyle For = BotStyle.Anybody);

/// <summary>
/// Which skills a bot uses and in what order, per skill tree. The game data says what a skill costs and whom it can
/// target but not what it is good for. That part is player knowledge and is written down here by hand,
/// checked on 2026-12-26 against the skill tree pages of wiki.aa-classic.com, which describe game version 3.5.
/// Skills are named and not numbered. The names are matched against the server's own skill names when the server runs,
/// so a name that this game version does not have is simply never matched.
/// A learned skill that is not listed here is still used, after the listed ones, when it is a plain attack on one enemy.
/// </summary>
public static class BotRotations
{
    /// <summary>Priority of a plain attack skill that has no rule of its own</summary>
    public const int UnlistedPriority = 100;

    private static readonly BotSkillRule[] s_rules =
    [
        // Battlerage closes the gap, trips and then spends the trip
        new("Charge", BotSkillUse.Attack, 10, Worth: BotWorth.Core, Leaps: true),
        new("Behind Enemy Lines", BotSkillUse.AttackGround, 11, Leaps: true),
        new("Tiger Strike", BotSkillUse.Attack, 15, Worth: BotWorth.Core, Leaps: true),
        new("Sunder Earth", BotSkillUse.AttackNear, 25, Worth: BotWorth.Core),
        new("Whirlwind Slash", BotSkillUse.AttackNear, 28, Worth: BotWorth.Core),
        new("Precision Strike", BotSkillUse.Attack, 30, Worth: BotWorth.Core),
        new("Terrifying Roar", BotSkillUse.AttackNear, 45, Worth: BotWorth.Nice),
        new("Triple Slash", BotSkillUse.Attack, 60, Worth: BotWorth.Filler),
        new("Battle Focus", BotSkillUse.SelfBuff, Worth: BotWorth.Core),
        new("Bondbreaker", BotSkillUse.BreakFree, Worth: BotWorth.Nice),
        // It drags a mob to the one who throws it and does no damage
        new("Lasso", BotSkillUse.Taunt, 45, Worth: BotWorth.Nice),
        // Frenzy stuns its user when it runs out
        new("Frenzy", BotSkillUse.Avoid),

        // Witchcraft is there for control, only a few of its spells hurt
        new("Focal Concussion", BotSkillUse.Attack, 22, Worth: BotWorth.Core),
        new("Enervate", BotSkillUse.Attack, 30, Worth: BotWorth.Core),
        new("Dahuta's Breath", BotSkillUse.AttackNear, 34, Worth: BotWorth.Core),
        // Earthen Grip breaks on the first hit, the two fears send a mob running into its neighbours
        new("Earthen Grip", BotSkillUse.Avoid),
        new("Banshee Wail", BotSkillUse.Avoid),
        new("Insidious Whisper", BotSkillUse.Avoid),
        new("Bubble Trap", BotSkillUse.Avoid),
        new("Lassitude", BotSkillUse.Avoid),
        new("Purge", BotSkillUse.Avoid),
        new("Play Dead", BotSkillUse.Avoid),
        new("Courageous Action", BotSkillUse.Avoid),
        new("Fiend's Knell", BotSkillUse.Avoid),

        // Defense
        new("Bull Rush", BotSkillUse.Attack, 12, Worth: BotWorth.Core),
        new("Shield Slam", BotSkillUse.Attack, 20, Worth: BotWorth.Core),
        new("Ollo's Hammer", BotSkillUse.Attack, 30, Worth: BotWorth.Core),
        // Both taunts. Somebody who is not the tank of a party leaves them alone.
        new("Boastful Roar", BotSkillUse.Taunt, 40, Worth: BotWorth.Core),
        new("Mocking Howl", BotSkillUse.Taunt, Worth: BotWorth.Core),
        new("Refreshment", BotSkillUse.SelfBuff, RecastSeconds: 1500, Worth: BotWorth.Core),
        new("Toughen", BotSkillUse.SelfBuff, RecastSeconds: 0, Worth: BotWorth.Core),
        new("Redoubt", BotSkillUse.Defend),
        new("Revitalizing Cheer", BotSkillUse.SelfHeal, Heal: BotHealKind.Own),
        new("Imprison", BotSkillUse.Avoid),
        new("Invincibility", BotSkillUse.Avoid),
        new("Fortress", BotSkillUse.Avoid),

        // Auramancy is the third tree of nearly everybody. Thwart inspires its user, which Vicious Implosion then spends.
        new("Thwart", BotSkillUse.AttackNear, 14, Worth: BotWorth.Core),
        new("Vicious Implosion", BotSkillUse.AttackNear, 18, Worth: BotWorth.Core),
        new("Comet's Boon", BotSkillUse.AttackAhead, 32, Worth: BotWorth.Core),
        new("Health Lift", BotSkillUse.PartyBuff, Worth: BotWorth.Core),
        new("Spell Shield", BotSkillUse.Defend),
        new("Shrug It Off", BotSkillUse.BreakFree),
        new("Liberation", BotSkillUse.BreakFree, Worth: BotWorth.Nice),
        new("Conversion Shield", BotSkillUse.Defend),
        new("Protective Wings", BotSkillUse.Avoid),
        new("Leech", BotSkillUse.Avoid),
        new("Mirror Warp", BotSkillUse.Avoid),
        new("Teleportation", BotSkillUse.Avoid),
        new("Meditate", BotSkillUse.Avoid),

        // Occultism impales, which is what lightning wants
        new("Stillness", BotSkillUse.AttackNear, 20, Worth: BotWorth.Nice),
        new("Hell Spear", BotSkillUse.AttackNear, 22, Worth: BotWorth.Core),
        new("Crippling Mire", BotSkillUse.Attack, 25, Worth: BotWorth.Core),
        new("Summon Crows", BotSkillUse.AttackNear, 38),
        new("Mana Force", BotSkillUse.Attack, 42, Worth: BotWorth.Nice),
        new("Absorb Lifeforce", BotSkillUse.Attack, 45),
        new("Mana Stars", BotSkillUse.Attack, 62, Worth: BotWorth.Filler),
        new("Retribution", BotSkillUse.Defend),
        // Three seconds of casting in the middle of a fight
        new("Urgency", BotSkillUse.Avoid),
        new("Telekinesis", BotSkillUse.Avoid),
        new("Summon Wraith", BotSkillUse.Avoid),
        new("Death's Vengeance", BotSkillUse.Avoid),

        // Archery opens with the longest shot, slows and stuns, the plain arrows come last
        new("Snipe", BotSkillUse.Attack, 12, Worth: BotWorth.Core),
        new("Snare", BotSkillUse.AttackNear, 20, Worth: BotWorth.Nice),
        new("Charged Bolt", BotSkillUse.Attack, 22, Worth: BotWorth.Core),
        new("Piercing Shot", BotSkillUse.Attack, 26, Worth: BotWorth.Core),
        new("Concussive Arrow", BotSkillUse.Attack, 30, Worth: BotWorth.Core),
        // Its ring of bones stands around the enemy and blocks the view of everybody outside, the tank and its party included
        new("Boneyard", BotSkillUse.Attack, 34, PlayersOnly: true),
        new("Missile Rain", BotSkillUse.AttackGround, 36),
        new("Endless Arrows", BotSkillUse.Attack, 60, Worth: BotWorth.Filler),
        new("Double Recurve", BotSkillUse.SelfBuff, RecastSeconds: 0, Worth: BotWorth.Core),
        new("Deadeye", BotSkillUse.SelfBuff, RecastSeconds: 0, Worth: BotWorth.Core),
        new("Intensity", BotSkillUse.SelfBuff, RecastSeconds: 0, Worth: BotWorth.Core),
        new("Float", BotSkillUse.Avoid),

        // Sorcery freezes, bursts and fills with fire
        new("Gods' Whip", BotSkillUse.AttackGround, 18, Worth: BotWorth.Core),
        new("Freezing Earth", BotSkillUse.AttackNear, 22),
        new("Chain Lightning", BotSkillUse.Attack, 24, Worth: BotWorth.Core),
        new("Freezing Arrow", BotSkillUse.Attack, 26, Worth: BotWorth.Core),
        new("Arc Lightning", BotSkillUse.Attack, 30, Worth: BotWorth.Core),
        new("Searing Rain", BotSkillUse.AttackNear, 40),
        new("Meteor Strike", BotSkillUse.AttackGround, 44),
        new("Flamebolt", BotSkillUse.Attack, 60, Worth: BotWorth.Filler),
        new("Insulating Lens", BotSkillUse.SelfBuff),
        new("Magic Circle", BotSkillUse.SelfBuff),
        new("Frigid Tracks", BotSkillUse.Avoid),
        new("Flame Barrier", BotSkillUse.Avoid),

        // Shadowplay marks, stuns and bleeds
        new("Shadow Step", BotSkillUse.CloseIn, 9, Worth: BotWorth.Core),
        new("Stalker's Mark", BotSkillUse.Attack, 12, Worth: BotWorth.Core),
        new("Overwhelm", BotSkillUse.Attack, 20, Worth: BotWorth.Core, Leaps: true),
        new("Shadowsmite", BotSkillUse.Attack, 22, Worth: BotWorth.Core),
        new("Pin Down", BotSkillUse.Attack, 24),
        new("Wallop", BotSkillUse.Attack, 30),
        new("Toxic Shot", BotSkillUse.Attack, 35),
        new("Throw Dagger", BotSkillUse.Attack, 40, Worth: BotWorth.Nice),
        new("Rapid Strike", BotSkillUse.Attack, 62, Worth: BotWorth.Filler),
        new("Freerunner", BotSkillUse.SelfBuff),
        new("Drop Back", BotSkillUse.Avoid),
        new("Stealth", BotSkillUse.Avoid),

        // Songcraft
        new("Healing Hymn", BotSkillUse.SelfHeal, 15, Worth: BotWorth.Core),
        new("Startling Strain", BotSkillUse.Attack, 24, Worth: BotWorth.Core),
        new("Dissonance", BotSkillUse.AttackGround, 36, Worth: BotWorth.Core),
        new("Rhythmic Renewal", BotSkillUse.SelfHeal, 40, Heal: BotHealKind.Area),
        new("Critical Discord", BotSkillUse.Attack, 58, Worth: BotWorth.Filler),
        new("Hummingbird Ditty", BotSkillUse.PartyBuff),
        new("Bloody Chantey", BotSkillUse.Song, 40, RecastSeconds: 6),
        new("Bulwark Ballad", BotSkillUse.Song, 45, RecastSeconds: 12, Worth: BotWorth.Nice),
        new("Ode to Recovery", BotSkillUse.Song, 50, RecastSeconds: 12, Worth: BotWorth.Nice),
        // Only makes the party run faster and keeps the better songs from being played
        new("Quickstep", BotSkillUse.Avoid),
        new("Alarm Call", BotSkillUse.Avoid),
        new("Grief's Cadence", BotSkillUse.Avoid),

        // Vitalism. Fervent Healing is the quick heal and can be cast five times in a row.
        // Antithesis hurts an enemy it is cast on, which is how a healer fights when nobody needs it.
        new("Fervent Healing", BotSkillUse.SelfHeal, 7, Worth: BotWorth.Core),
        new("Mend", BotSkillUse.SelfHeal, 8, Heal: BotHealKind.Area, Worth: BotWorth.Core),
        new("Resurgence", BotSkillUse.SelfHeal, 10, Heal: BotHealKind.OverTime, Worth: BotWorth.Core),
        new("Antithesis", BotSkillUse.SelfHeal, 20, Worth: BotWorth.Core),
        new("Renewal", BotSkillUse.SelfHeal, 30, Heal: BotHealKind.OverTime, Worth: BotWorth.Nice),
        new("Revive", BotSkillUse.Revive, Worth: BotWorth.Core),
        new("Aranzeb's Boon", BotSkillUse.PartyBuff, Worth: BotWorth.Core),
        // Curses an enemy, who then takes more damage
        new("Mirror Light", BotSkillUse.Attack, 20),
        new("Skewer", BotSkillUse.AttackGround, 30),
        new("Holy Bolt", BotSkillUse.Attack, 56, Worth: BotWorth.Filler),
        new("Infuse", BotSkillUse.Avoid),
        new("Whirlwind's Blessing", BotSkillUse.Avoid)
    ];

    // The passives that count for more than the rest, and those that only help some bots.
    // Every passive that is not listed is good for anybody who knows its tree.
    private static readonly BotPassiveRule[] s_passives =
    [
        new("Weapon Mastery", BotWorth.Core),
        new("Dual-Wield Proficiency", BotWorth.Nice, BotStyle.None),
        new("Folding Time", BotWorth.Good, BotStyle.Casters),
        new("Illusion's Favor", BotWorth.Nice),
        new("Magic Detection", BotWorth.Nice),
        new("Baleful Recharge", BotWorth.Nice),
        new("Augment Witchcraft", BotWorth.Nice, BotStyle.None),
        new("Guardian", BotWorth.Core, BotStyle.Tank),
        new("Bear's Vigor", BotWorth.Core),
        // Both work with a shield only, and archers and most melee fighters carry none
        new("Supplemental Block", BotWorth.Good, BotStyle.Tank | BotStyle.Healer),
        new("Shield Edge", BotWorth.Good, BotStyle.Tank | BotStyle.Healer),
        new("Spry Fortress", BotWorth.Nice),
        new("Inspiration Cloak", BotWorth.Nice),
        new("Unassailable", BotWorth.Nice),
        new("Teleportation Discipline", BotWorth.Nice, BotStyle.None),
        new("Caster's Enrichment", BotWorth.Good, BotStyle.Casters),
        new("Overpowered Spell Locus", BotWorth.Nice, BotStyle.Casters),
        new("Evasion", BotWorth.Nice),
        new("Marksman", BotWorth.Core),
        new("Feral Claws", BotWorth.Core),
        new("Magic Precision", BotWorth.Core),
        new("Aranzeb's Infusion", BotWorth.Core),
        new("Recuperation", BotWorth.Nice),
        new("Piercing", BotWorth.Core, BotStyle.Physical),
        new("Evasive Counterstrike", BotWorth.Nice),
        new("Consecutive Evasion", BotWorth.Nice),
        new("Disregard", BotWorth.Good, BotStyle.Anybody & ~BotStyle.Tank),
        new("Loophole", BotWorth.Nice),
        new("Bloodthirst Intensified", BotWorth.Good, BotStyle.Melee),
        new("Zeal", BotWorth.Core),
        new("Syncopation", BotWorth.Good, BotStyle.Casters),
        new("Uptempo", BotWorth.Good, BotStyle.Casters),
        new("Hold the Note", BotWorth.Nice, BotStyle.None),
        new("Disciplined Performance", BotWorth.Nice),
        new("Loudspeaker", BotWorth.Nice, BotStyle.None),
        new("Allegretto", BotWorth.Nice),
        new("Defiance", BotWorth.Core)
    ];

    // Skills that stun, trip or silence, used on an enemy that is casting
    private static readonly HashSet<string> s_interrupts = new(
        new[] { "Focal Concussion", "Bull Rush", "Shield Slam", "Stillness", "Overwhelm" }.Select(Normalize));

    /// <summary>True for a skill that stops what its target is casting</summary>
    public static bool IsInterrupt(string skillName)
    {
        return !string.IsNullOrWhiteSpace(skillName) && s_interrupts.Contains(Normalize(skillName));
    }

    private static readonly Dictionary<string, BotSkillRule> s_byName =
        s_rules.ToDictionary(rule => Normalize(rule.Name), rule => rule);

    private static readonly Dictionary<string, BotPassiveRule> s_passivesByName =
        s_passives.ToDictionary(rule => Normalize(rule.Name), rule => rule);

    /// <summary>The table of passives, for reporting which of them the server's data matched</summary>
    public static IReadOnlyList<BotPassiveRule> Passives => s_passives;

    /// <summary>
    /// How much a passive is worth and to whom
    /// </summary>
    /// <param name="name">Name of the passive as the game data has it, in English</param>
    public static BotPassiveRule PassiveRule(string name)
    {
        return !string.IsNullOrWhiteSpace(name) && s_passivesByName.TryGetValue(Normalize(name), out var rule) ? rule : new BotPassiveRule(name, BotWorth.Good);
    }

    /// <summary>True for the uses that are aimed at the enemy</summary>
    public static bool IsAttack(BotSkillUse use)
    {
        return use is BotSkillUse.Attack or BotSkillUse.AttackNear or BotSkillUse.AttackGround or BotSkillUse.AttackAhead or BotSkillUse.CloseIn;
    }

    /// <summary>True for the attacks that hit everything in some place</summary>
    public static bool IsArea(BotSkillUse use)
    {
        return use is BotSkillUse.AttackNear or BotSkillUse.AttackGround or BotSkillUse.AttackAhead;
    }

    /// <summary>
    /// How much a bot wants a skill
    /// </summary>
    /// <param name="isRoleTree">It belongs to the tree the bot does its work with</param>
    /// <param name="isFillerTree">It belongs to the tree whose plain attack the bot uses</param>
    /// <param name="maxRange">How far the skill reaches, in meters</param>
    /// <returns>Null for a skill the bot has no use for</returns>
    public static BotWorth? WorthOf(BotSkillRule rule, BotStyle style, bool isRoleTree, bool isFillerTree, float maxRange)
    {
        if (rule.Use == BotSkillUse.Avoid)
            return null;
        if (rule.Worth == BotWorth.Filler)
            return isFillerTree ? BotWorth.Core : null;

        // No archer walks up to its enemy to use a knife
        var isRanged = (style & BotStyle.Ranged) != 0;
        if (isRanged && (rule.Use == BotSkillUse.CloseIn || (rule.Use == BotSkillUse.Attack && maxRange is > 0f and <= MeleeSkillRange)))
            return null;

        // What strikes around the bot rarely reaches anything from afar, and a healer has other things to do
        var helpsLess = !isRoleTree && ((isRanged && rule.Use == BotSkillUse.AttackNear) || (style == BotStyle.Healer && IsAttack(rule.Use)));
        return helpsLess && rule.Worth == BotWorth.Core ? BotWorth.Good : helpsLess ? BotWorth.Nice : rule.Worth;
    }

    /// <summary>A skill that reaches no further than this is for melee, in meters</summary>
    private const float MeleeSkillRange = 5f;

    /// <summary>Every rule, for reporting which of them the server's data matched</summary>
    public static IReadOnlyList<BotSkillRule> Rules => s_rules;

    /// <summary>
    /// The rule for a skill
    /// </summary>
    /// <param name="skillName">Name of the skill as the game data has it, in English</param>
    /// <param name="rule">The rule, when there is one</param>
    /// <returns>False for skills the table does not list</returns>
    public static bool TryFind(string skillName, out BotSkillRule rule)
    {
        rule = default;
        return !string.IsNullOrWhiteSpace(skillName) && s_byName.TryGetValue(Normalize(skillName), out rule);
    }

    /// <summary>
    /// How a listed skill is really used, given what the game data says about it. A toggle is kept on and not recast,
    /// whatever kind of buff the table calls it. Attacks that toggle are left out, the bot cannot aim something it holds.
    /// </summary>
    public static BotSkillUse EffectiveUse(BotSkillUse listed, bool isToggle)
    {
        if (!isToggle || listed == BotSkillUse.Avoid)
            return listed;

        return listed is BotSkillUse.SelfBuff or BotSkillUse.PartyBuff or BotSkillUse.Defend or BotSkillUse.SelfHeal or BotSkillUse.Toggle ? BotSkillUse.Toggle : BotSkillUse.Avoid;
    }

    /// <summary>
    /// Whether a toggle should be on: in a fight with mana to spare. Off again once mana runs low or the fight is over.
    /// </summary>
    public static bool WantsToggleOn(bool fighting, int manaPercent, bool isOn, int startManaPercent, int stopManaPercent)
    {
        if (!fighting)
            return false;

        return isOn ? manaPercent >= stopManaPercent : manaPercent >= startManaPercent;
    }

    /// <summary>
    /// Skill names differ in case, spacing and the kind of apostrophe between sources
    /// </summary>
    private static string Normalize(string name)
    {
        // Some skills carry a tag in front of the name, such as "[Perform]" on songs
        var tagEnd = name.StartsWith('[') ? name.IndexOf(']') : -1;
        if (tagEnd >= 0)
            name = name[(tagEnd + 1)..];

        var buffer = new char[name.Length];
        var length = 0;
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c))
                buffer[length++] = char.ToLowerInvariant(c);
        }

        return new string(buffer, 0, length);
    }
}
