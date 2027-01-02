using System.Collections.Concurrent;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Models.Game.Skills.Effects;
using AAEmu.Game.Models.Game.Skills.Plots.Tree;
using AAEmu.Game.Models.Game.Skills.Templates;
using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// What the effects of a skill say about it. Most skills of this game version run as a script, and what they do is only written there.
/// Worked out once per skill.
/// </summary>
public sealed class BotSkillFacts
{
    /// <summary>A bonus smaller than this is no reason to use the skill first</summary>
    private const float WorthwhileBonus = 1.1f;

    private static readonly ConcurrentDictionary<uint, BotSkillFacts> s_known = new();

    /// <summary>The cast that can follow this one for a moment, null for a skill without one</summary>
    public SkillTemplate Next { get; }

    /// <summary>What has to be wrong with an enemy for the skill to hit it harder, as tags of buffs</summary>
    public IReadOnlyList<uint> BonusTags { get; }

    /// <summary>What it puts on somebody</summary>
    public IReadOnlyList<uint> Buffs { get; }

    /// <summary>Who has a buff with this tag gets nothing from the skill, 0 when there is no such tag</summary>
    public uint RefusedByTag { get; }

    /// <summary>Whether it hurts anybody</summary>
    public bool DealsDamage { get; }

    /// <summary>Damage that does not depend on who uses it, 0 for a skill without any</summary>
    public int FixedDamage { get; }

    /// <summary>How long its user stands still for it, in milliseconds</summary>
    public int CastMs { get; }

    private BotSkillFacts(SkillTemplate template)
    {
        var effects = template.Effects.Select(effect => effect.Template).ToList();
        CastMs = Math.Max(template.CastingTime, template.ChannelingTime);
        if (template.Plot?.Tree?.RootNode is { } root)
        {
            foreach (var node in NodesOf(root))
            {
                effects.AddRange(node.Event.Effects.Select(effect => SkillManager.Instance.GetEffectTemplate(effect.ActualId, effect.ActualType)));
                if (node.ParentNextEvent is { } edge && (edge.Casting || edge.Channeling))
                    CastMs = Math.Max(CastMs, edge.Delay);
            }
        }

        var followUp = effects.OfType<SpecialEffect>().FirstOrDefault(effect => effect is { SpecialEffectTypeId: SpecialType.Combo, Value1: > 0 });
        Next = followUp == null ? null : SkillManager.Instance.GetSkillTemplate((uint)followUp.Value1);

        var damage = effects.OfType<DamageEffect>().ToList();
        DealsDamage = damage.Count > 0;
        FixedDamage = damage.Where(effect => effect.UseFixedDamage).Select(effect => effect.FixedMin).DefaultIfEmpty().Max();
        BonusTags = damage.Where(effect => effect.TargetBuffTagId > 0 && effect.TargetBuffBonusMul > WorthwhileBonus)
            .Select(effect => effect.TargetBuffTagId).Distinct().ToList();
        var refusals = template.Effects.Where(effect => effect.Template is BuffEffect).Select(effect => effect.TargetNoBuffTagId).Distinct().ToList();
        RefusedByTag = refusals.Count == 1 ? refusals[0] : 0;
        Buffs = effects.OfType<BuffEffect>().Where(effect => effect.Buff != null).Select(effect => effect.Buff.Id).Distinct().ToList();
    }

    public static BotSkillFacts Of(SkillTemplate template) => s_known.GetOrAdd(template.Id, _ => new BotSkillFacts(template));

    private static List<PlotNode> NodesOf(PlotNode root)
    {
        // A script can come back to an event it had before
        var nodes = new List<PlotNode> { root };
        var seen = new HashSet<PlotNode> { root };
        for (var i = 0; i < nodes.Count; i++)
            nodes.AddRange(nodes[i].Children.Where(seen.Add));
        return nodes;
    }

    /// <summary>Whether something the skill puts on somebody is on a unit now, or something that does the same</summary>
    public bool IsOn(BaseUnit unit)
    {
        foreach (var buff in Buffs)
        {
            if (unit.Buffs.CheckBuff(buff))
                return true;
        }

        return RefusedByTag > 0 && unit.Buffs.CheckBuffTag(RefusedByTag);
    }

    /// <summary>Whether the skill would hit a unit harder than usual now</summary>
    public bool HitsHarder(BaseUnit unit)
    {
        foreach (var tag in BonusTags)
        {
            if (unit.Buffs.CheckBuffTag(tag))
                return true;
        }

        return false;
    }
}
