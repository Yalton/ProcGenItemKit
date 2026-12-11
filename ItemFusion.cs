#nullable enable
using System;
using System.Collections.Generic;

namespace ProcGenItemKit;

/// <summary>
/// Combines two rolled items into one, taking affixes from both.
/// </summary>
/// <remarks>
/// Fusion is what stops a loot game becoming a disposal problem: a player who has fourteen
/// mediocre items has something to do with them other than sell them. The rule that makes it
/// work is that fusion must be able to <em>lose</em> something — an unconditional merge of
/// every affix produces one item that invalidates the whole system.
/// </remarks>
public static class ItemFusion
{
    // The first use of any kit type prints the liveness marker.
    static ItemFusion() => KitLive.Announce();

    /// <summary>
    /// Fuses two items into one of <paramref name="resultTier"/>.
    /// </summary>
    /// <remarks>
    /// Affixes are drawn alternately from each parent, strongest first, until the result tier's
    /// affix ceiling is reached. Alternating rather than taking the globally strongest means
    /// both parents are represented, so a fusion reads as a combination rather than as the
    /// better item with extra steps.
    /// <para>
    /// When both parents carry the same trigger and action, they are merged into one affix
    /// whose magnitude is the stronger plus <paramref name="stackBonus"/> of the weaker — so
    /// fusing two similar items concentrates rather than duplicating, and the duplicate does
    /// not waste a slot.
    /// </para>
    /// </remarks>
    /// <param name="a">First parent.</param>
    /// <param name="b">Second parent.</param>
    /// <param name="resultTier">Tier of the fused item; its affix range caps the result.</param>
    /// <param name="roll">Used only to pick the affix count within the tier's range.</param>
    /// <param name="stackBonus">
    /// Fraction from 0 to 1 of the weaker duplicate's magnitude folded into the stronger.
    /// Zero discards the duplicate entirely.
    /// </param>
    public static RolledItem Fuse(
        RolledItem a, RolledItem b, QualityTier resultTier, IRollSource roll, float stackBonus = 0.5f)
    {
        if (a is null) throw new ArgumentNullException(nameof(a));
        if (b is null) throw new ArgumentNullException(nameof(b));
        if (roll is null) throw new ArgumentNullException(nameof(roll));

        var min = Math.Max(0, resultTier.MinAffixes);
        var max = Math.Max(min, resultTier.MaxAffixes);
        var capacity = min == max ? min : roll.NextInt(min, max);

        var left = Sorted(a.Affixes);
        var right = Sorted(b.Affixes);

        var merged = new List<RolledAffix>();
        var takeFromLeft = true;
        int li = 0, ri = 0;

        while (merged.Count < capacity && (li < left.Count || ri < right.Count))
        {
            RolledAffix candidate;
            if (takeFromLeft && li < left.Count) candidate = left[li++];
            else if (!takeFromLeft && ri < right.Count) candidate = right[ri++];
            else if (li < left.Count) candidate = left[li++];
            else candidate = right[ri++];

            takeFromLeft = !takeFromLeft;

            var existing = IndexOfSameEffect(merged, candidate);
            if (existing >= 0)
            {
                var kept = merged[existing];
                var stronger = Math.Max(kept.Magnitude, candidate.Magnitude);
                var weaker = Math.Min(kept.Magnitude, candidate.Magnitude);
                merged[existing] = kept with
                {
                    Magnitude = stronger + weaker * Math.Clamp(stackBonus, 0f, 1f),
                };
                continue;   // a duplicate must not consume a slot
            }

            merged.Add(candidate);
        }

        return new RolledItem(resultTier.Id, merged);
    }

    private static List<RolledAffix> Sorted(IReadOnlyList<RolledAffix> affixes)
    {
        var copy = new List<RolledAffix>(affixes);
        copy.Sort((x, y) => y.Magnitude.CompareTo(x.Magnitude));
        return copy;
    }

    /// <summary>Two affixes are the same effect when trigger and action match. The condition
    /// is deliberately not compared — "on hit, ignite" and "on hit, while airborne, ignite"
    /// are the same effect with different uptime, and stacking them reads correctly.</summary>
    private static int IndexOfSameEffect(List<RolledAffix> merged, RolledAffix candidate)
    {
        for (var i = 0; i < merged.Count; i++)
            if (merged[i].TriggerId == candidate.TriggerId &&
                merged[i].ActionId == candidate.ActionId) return i;
        return -1;
    }
}
