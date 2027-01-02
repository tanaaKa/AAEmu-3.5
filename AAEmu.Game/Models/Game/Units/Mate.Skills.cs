using AAEmu.Game.Core.Managers;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.Skills;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Static;
using AAEmu.Game.Models.Game.Skills.Templates;

namespace AAEmu.Game.Models.Game.Units;

/// <summary>
/// The skills a pet uses on its own while it fights
/// </summary>
public sealed partial class Mate
{
    internal enum FightSkillKind
    {
        /// <summary>Not for a pet that fights on its own</summary>
        None,
        /// <summary>Goes at the enemy</summary>
        Attack,
        /// <summary>Hits everybody around the pet</summary>
        Around,
        Heal,
        /// <summary>Makes the pet or its owner stronger</summary>
        Strengthen
    }

    /// <summary>A pet heals itself below this share of its health</summary>
    private const float HealBelowPercent = 75f;

    /// <summary>Tricks and poses have a shorter cooldown than this</summary>
    private const int ShortestBuffCooldown = 10000;

    private static readonly TimeSpan s_skillRetryAfter = TimeSpan.FromSeconds(5);

    private readonly List<FightSkill> _fightSkills = [];
    private readonly Dictionary<uint, int> _usedSkills = [];

    private sealed class FightSkill(SkillTemplate template, FightSkillKind kind)
    {
        public SkillTemplate Template { get; } = template;
        public FightSkillKind Kind { get; } = kind;
        public DateTime NextTry { get; set; }
    }

    /// <summary>
    /// What a skill is good for in a fight
    /// </summary>
    internal static FightSkillKind Classify(SkillTemplate template)
    {
        if (template == null || template.CooldownTime <= 0)
            return FightSkillKind.None;
        if (template.TargetType == SkillTargetType.Hostile)
            return FightSkillKind.Attack;
        if (template.TargetType != SkillTargetType.Self)
            return FightSkillKind.None;
        if (template.TargetRelation == SkillTargetRelation.Hostile)
            return FightSkillKind.Around;
        if (template.Effects?.Any(effect => effect.Template is HealEffect) == true)
            return FightSkillKind.Heal;
        return template.CooldownTime >= ShortestBuffCooldown ? FightSkillKind.Strengthen : FightSkillKind.None;
    }

    private void LearnFightSkills()
    {
        _usedSkills.Clear();
        if (_fightSkills.Count > 0)
            return;

        foreach (var skillId in MateGameData.Instance.GetSkillsOfMate(TemplateId))
        {
            // The other skills of a pet need somebody in its saddle
            if (!SkillAuthorityGameData.Instance.GetMountSkills(TemplateId, skillId, true).Any(row => !row.CheckAttachPoint))
                continue;
            var template = SkillManager.Instance.GetSkillTemplate(skillId);
            if (Classify(template) is var kind and not FightSkillKind.None)
                _fightSkills.Add(new FightSkill(template, kind));
        }
    }

    /// <summary>
    /// Uses the first skill that is ready and fits, healing comes first. A used skill goes to the end of the line.
    /// </summary>
    /// <returns>True when a skill was used</returns>
    private bool UseNextSkill(Unit prey, float distance, DateTime now)
    {
        if (_fightSkills.Count == 0 || GlobalCooldown >= now)
            return false;

        foreach (var skill in _fightSkills.OrderByDescending(skill => skill.Kind == FightSkillKind.Heal).ToList())
        {
            if (now < skill.NextTry || Cooldowns.CheckCooldown(skill.Template.Id) || !Fits(skill, distance))
                continue;

            var result = Cast(skill, prey);
            skill.NextTry = now + s_skillRetryAfter;
            if (result != SkillResult.Success)
            {
                Logger.Debug($"Pet {Name} ({ObjId}) could not use {skill.Template.Id} on {prey.ObjId}, {result}");
                continue;
            }

            _fightSkills.Remove(skill);
            _fightSkills.Add(skill);
            _usedSkills[skill.Template.Id] = _usedSkills.GetValueOrDefault(skill.Template.Id) + 1;
            _lastProgress = now;
            return true;
        }

        return false;
    }

    private bool Fits(FightSkill skill, float distance) => skill.Kind switch
    {
        FightSkillKind.Heal => Hp < MaxHp * HealBelowPercent / 100f,
        FightSkillKind.Attack => distance >= skill.Template.MinRange && distance <= Math.Max(skill.Template.MaxRange, 1),
        FightSkillKind.Around => distance <= Math.Max(skill.Template.TargetAreaRadius, SwingRange),
        _ => distance <= SwingRange
    };

    private SkillResult Cast(FightSkill skill, Unit prey)
    {
        Stand(prey);
        var target = new SkillCastUnitTarget(skill.Kind == FightSkillKind.Attack ? prey.ObjId : ObjId);
        return new Skill(skill.Template, this).Use(this, new SkillCasterUnit(ObjId), target,
            SkillObject.GetByType(SkillObjectType.None), false, out _);
    }

    private string DescribeUsedSkills() => _usedSkills.Count == 0
        ? "none"
        : string.Join(", ", _usedSkills.Select(used => $"{used.Key} x{used.Value}"));
}
