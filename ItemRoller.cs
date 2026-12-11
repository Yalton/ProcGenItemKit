#nullable enable
using System;
using System.Collections.Generic;

namespace ProcGenItemKit;

/// <summary>
/// Rolls items as <b>trigger + condition + action</b> triples with a magnitude scaled by how
/// hard the trigger is to satisfy.
/// </summary>
/// <remarks>
/// The shape is the idea. An affix is not a stat line; it is <em>when</em>, <em>if</em> and
/// <em>what</em>. That gives combinatorial variety from three small authored tables, and it
/// means adding one new action multiplies with every trigger you already have rather than
/// adding one item.
/// <para>
/// Everything is caller-defined ids. The module never knows what "on kill" or "ignite" mean,
/// which is what lets the same roller produce weapon mods, character perks or ship parts.
/// </para>
/// </remarks>
public sealed class ItemRoller
{
    private readonly IReadOnlyList<TriggerDef> _triggers;
    private readonly IReadOnlyList<ConditionDef> _conditions;
    private readonly IReadOnlyList<ActionDef> _actions;
    private readonly RollSettings _settings;

    public ItemRoller(
        IReadOnlyList<TriggerDef> triggers,
        IReadOnlyList<ConditionDef> conditions,
        IReadOnlyList<ActionDef> actions,
        RollSettings settings = default)
    {
        KitLive.Announce();
        _triggers = triggers ?? throw new ArgumentNullException(nameof(triggers));
        _conditions = conditions ?? throw new ArgumentNullException(nameof(conditions));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));

        // default(RollSettings) zeroes every probability, silently producing items with no
        // conditions and no permanent affixes at all. Note that `new RollSettings()` is the
        // SAME zeroed value — a record struct's parameterless constructor does not run the
        // primary constructor — so the fallback must name the numbers explicitly.
        _settings = settings.Equals(default(RollSettings))
            ? RollSettings.Default
            : settings;
    }

    public RollSettings Settings => _settings;

    /// <summary>
    /// Rolls one item of the given tier. Returns an item with no affixes when the tables
    /// cannot produce one — no trigger with a positive weight, or no action.
    /// </summary>
    public RolledItem Roll(QualityTier tier, IRollSource roll)
    {
        if (roll is null) throw new ArgumentNullException(nameof(roll));

        var affixes = new List<RolledAffix>();
        var count = RollAffixCount(tier, roll);

        for (var i = 0; i < count; i++)
        {
            var affix = RollAffix(tier, roll);
            if (affix is { } rolled) affixes.Add(rolled);
        }

        return new RolledItem(tier.Id, affixes);
    }

    /// <summary>How many affixes this tier grants. Clamped so a mis-authored tier cannot
    /// produce a negative count or an inverted range.</summary>
    public int RollAffixCount(QualityTier tier, IRollSource roll)
    {
        var min = Math.Max(0, tier.MinAffixes);
        var max = Math.Max(min, tier.MaxAffixes);
        return min == max ? min : roll.NextInt(min, max);
    }

    /// <summary>Rolls a single affix, or null when the tables cannot produce one.</summary>
    public RolledAffix? RollAffix(QualityTier tier, IRollSource roll)
    {
        var permanentWanted = roll.NextFloat(0f, 1f) < _settings.PermanentChance;

        var trigger = PickTrigger(permanentWanted, roll);
        if (trigger is not { } chosenTrigger) return null;

        var action = PickAction(chosenTrigger.IsPermanent, roll);
        if (action is not { } chosenAction) return null;

        ConditionDef? condition = null;
        if (_conditions.Count > 0 && roll.NextFloat(0f, 1f) < _settings.ConditionChance)
            condition = PickWeighted(_conditions, c => c.Weight, roll);

        var min = Math.Min(tier.MinValue, tier.MaxValue);
        var max = Math.Max(tier.MinValue, tier.MaxValue);
        var magnitude = roll.NextFloat(min, max)
                        * chosenTrigger.PowerMultiplier
                        * (condition?.PowerMultiplier ?? 1f);

        return new RolledAffix(
            chosenTrigger.Id, condition?.Id, chosenAction.Id, magnitude, chosenTrigger.IsPermanent);
    }

    /// <summary>
    /// Picks a trigger, preferring permanent ones when the roll asked for one. Falls back to
    /// the whole pool rather than failing: a caller whose tables have no permanent triggers
    /// should still get items.
    /// </summary>
    private TriggerDef? PickTrigger(bool preferPermanent, IRollSource roll)
    {
        if (preferPermanent)
        {
            var permanent = new List<TriggerDef>();
            for (var i = 0; i < _triggers.Count; i++)
                if (_triggers[i].IsPermanent && _triggers[i].Weight > 0) permanent.Add(_triggers[i]);

            if (permanent.Count > 0) return PickWeighted(permanent, t => t.Weight, roll);
        }

        return PickWeighted(_triggers, t => t.Weight, roll);
    }

    /// <summary>
    /// Picks an action. On an <em>active</em> trigger, stat-modifier actions have their weight
    /// scaled down so fired effects dominate — suppressed, never excluded, so a stat-mod on a
    /// fired trigger stays possible and therefore interesting when it happens.
    /// </summary>
    private ActionDef? PickAction(bool triggerIsPermanent, IRollSource roll)
    {
        var weights = new int[_actions.Count];
        for (var i = 0; i < _actions.Count; i++)
        {
            var weight = _actions[i].Weight;
            if (weight <= 0) { weights[i] = 0; continue; }

            if (!triggerIsPermanent && _actions[i].IsStatModifier)
            {
                var scaled = (int)Math.Round(weight * _settings.StatModWeightMultiplierOnActive);
                // Never round a positive weight down to impossible.
                weights[i] = Math.Max(1, scaled);
            }
            else
            {
                weights[i] = weight;
            }
        }

        var index = PickWeightedIndex(weights, roll);
        return index < 0 ? null : _actions[index];
    }

    private static T? PickWeighted<T>(IReadOnlyList<T> items, Func<T, int> weightOf, IRollSource roll)
        where T : struct
    {
        var weights = new int[items.Count];
        for (var i = 0; i < items.Count; i++) weights[i] = weightOf(items[i]);

        var index = PickWeightedIndex(weights, roll);
        return index < 0 ? null : items[index];
    }

    /// <summary>Proportional index selection. Non-positive weights are excluded entirely
    /// rather than made unlikely — a zero weight means "cannot happen".</summary>
    private static int PickWeightedIndex(IReadOnlyList<int> weights, IRollSource roll)
    {
        var total = 0;
        for (var i = 0; i < weights.Count; i++)
            if (weights[i] > 0) total += weights[i];
        if (total <= 0) return -1;

        var pick = roll.NextInt(1, total);
        var accumulated = 0;
        for (var i = 0; i < weights.Count; i++)
        {
            if (weights[i] <= 0) continue;
            accumulated += weights[i];
            if (pick <= accumulated) return i;
        }

        for (var i = weights.Count - 1; i >= 0; i--)
            if (weights[i] > 0) return i;
        return -1;
    }
}
