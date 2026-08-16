#nullable enable
using System.Collections.Generic;

namespace ProcGenItemKit;

/// <summary>
/// Source of randomness. An interface rather than a delegate pair because the roller needs
/// both integer and float ranges and threading two delegates through every call is noise.
/// </summary>
/// <remarks>
/// Wrap whatever you already use. A seeded generator makes a roll reproducible, which is what
/// lets you ship a "same seed, same loot" run and debug a report of a broken item.
/// </remarks>
public interface IRollSource
{
    /// <summary>Inclusive on both ends.</summary>
    int NextInt(int minInclusive, int maxInclusive);

    float NextFloat(float min, float max);
}

/// <summary>
/// When an affix fires. Rarer or more powerful trigger conditions carry a bigger multiplier,
/// so an effect that only happens on a multikill is worth more than one that happens on every
/// shot.
/// </summary>
/// <param name="Id">Caller-defined trigger id.</param>
/// <param name="PowerMultiplier">
/// Scales the rolled magnitude. This is the whole balance lever: a trigger that fires
/// constantly should sit below 1.5, one that fires rarely above 2.
/// </param>
/// <param name="Weight">Selection weight. Zero excludes it.</param>
/// <param name="IsPermanent">
/// True for triggers that mean "while attached" or "while equipped" — the affix becomes a
/// standing modifier rather than something that fires. See <see cref="RollSettings"/>.
/// </param>
public readonly record struct TriggerDef(
    string Id, float PowerMultiplier, int Weight, bool IsPermanent = false);

/// <summary>
/// An optional extra requirement on a trigger — "on hit, <em>while below half health</em>".
/// </summary>
/// <param name="Id">Caller-defined condition id.</param>
/// <param name="Weight">Selection weight. Zero excludes it.</param>
/// <param name="PowerMultiplier">
/// Scales magnitude further, because a condition makes the affix fire less often. Values
/// below 1 would make conditions a downside for no gain.
/// </param>
public readonly record struct ConditionDef(string Id, int Weight, float PowerMultiplier = 1f);

/// <summary>
/// What an affix actually does.
/// </summary>
/// <param name="Id">Caller-defined action id.</param>
/// <param name="Weight">Selection weight. Zero excludes it.</param>
/// <param name="IsStatModifier">
/// True for actions that are a flat stat change. These are the natural fit for a permanent
/// trigger and a poor fit for an active one — "on kill, +2 armour, for three seconds" is a
/// worse item than "on kill, explode". <see cref="RollSettings"/> suppresses them on active
/// triggers rather than excluding them.
/// </param>
public readonly record struct ActionDef(string Id, int Weight, bool IsStatModifier = false);

/// <summary>
/// A rarity band: how strong its affixes roll, and how many it gets.
/// </summary>
/// <param name="Id">Caller-defined tier id.</param>
/// <param name="MinValue">Lower bound of the base magnitude roll.</param>
/// <param name="MaxValue">Upper bound of the base magnitude roll.</param>
/// <param name="MinAffixes">Fewest affixes an item of this tier receives.</param>
/// <param name="MaxAffixes">Most affixes an item of this tier receives.</param>
public readonly record struct QualityTier(
    string Id, float MinValue, float MaxValue, int MinAffixes, int MaxAffixes);

/// <summary>One rolled affix.</summary>
/// <param name="TriggerId">Which trigger fires it.</param>
/// <param name="ConditionId">Extra requirement, or null.</param>
/// <param name="ActionId">What it does.</param>
/// <param name="Magnitude">Final rolled value, after every multiplier.</param>
/// <param name="IsPermanent">Whether this is a standing modifier rather than a fired effect.</param>
public readonly record struct RolledAffix(
    string TriggerId, string? ConditionId, string ActionId, float Magnitude, bool IsPermanent);

/// <summary>A rolled item: its tier and its affixes.</summary>
public sealed record RolledItem(string TierId, IReadOnlyList<RolledAffix> Affixes)
{
    public bool IsEmpty => Affixes.Count == 0;
}

/// <summary>
/// The knobs that decide the character of the loot, rather than its numbers.
/// </summary>
/// <param name="ConditionChance">
/// Probability from 0 to 1 that an affix gets an extra condition. Conditions make items read
/// as more specific and more interesting; too many and every item is a paragraph.
/// </param>
/// <param name="PermanentChance">
/// Probability that an affix's trigger is forced to a permanent one, producing a standing
/// modifier rather than a fired effect. Around half is a good starting point: an item of
/// purely fired effects has no presence when nothing is happening.
/// </param>
/// <param name="StatModWeightMultiplierOnActive">
/// Multiplies a stat-modifier action's selection weight when the trigger is active rather
/// than permanent. Below 1 makes non-stat actions dominate fired affixes without ever making
/// a stat-mod impossible — which matters, because "on kill, +5 damage briefly" is a fine
/// affix occasionally and a boring one always.
/// </param>
public readonly record struct RollSettings(
    float ConditionChance = 0.5f,
    float PermanentChance = 0.5f,
    float StatModWeightMultiplierOnActive = 0.25f)
{
    /// <summary>
    /// Sensible starting values, spelled out rather than relying on the primary constructor's
    /// defaults.
    /// </summary>
    /// <remarks>
    /// A record struct's <c>new RollSettings()</c> does <b>not</b> run the primary constructor,
    /// so it zeroes every field instead of applying the defaults written above — producing a
    /// roller that silently never rolls a condition or a permanent affix. This property is the
    /// only safe way to say "the defaults".
    /// </remarks>
    public static RollSettings Default => new(0.5f, 0.5f, 0.25f);
}
