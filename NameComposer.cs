#nullable enable
using System.Collections.Generic;

namespace ProcGenItemKit;

/// <summary>
/// Builds a readable name for a rolled item from adjective pools keyed by what it actually
/// does.
/// </summary>
/// <remarks>
/// Most affix systems generate mechanics and leave the copy to a human, so procedural items
/// end up called "Rare Module #4". Naming from the rolled content instead means an item that
/// ignites things is a <i>Scorching</i> something — the name carries information, and players
/// learn to read it.
/// <para>
/// Pools are registered per action id, so the vocabulary stays yours. An action with no
/// registered adjective simply contributes none.
/// </para>
/// </remarks>
public sealed class NameComposer
{
    /// <summary>Creates one. The first kit object in a process prints the liveness marker.</summary>
    public NameComposer() => KitLive.Announce();

    private readonly Dictionary<string, List<string>> _adjectivesByAction = new();
    private readonly Dictionary<string, List<string>> _nounsByTier = new();
    private readonly List<string> _fallbackNouns = new();

    /// <summary>Registers adjectives describing what an action does.</summary>
    public NameComposer AddAdjectives(string actionId, params string[] adjectives)
    {
        if (string.IsNullOrEmpty(actionId) || adjectives.Length == 0) return this;
        if (!_adjectivesByAction.TryGetValue(actionId, out var pool))
            _adjectivesByAction[actionId] = pool = new List<string>();
        pool.AddRange(adjectives);
        return this;
    }

    /// <summary>Registers nouns for a tier — how the item is referred to at that rarity.</summary>
    public NameComposer AddNouns(string tierId, params string[] nouns)
    {
        if (string.IsNullOrEmpty(tierId) || nouns.Length == 0) return this;
        if (!_nounsByTier.TryGetValue(tierId, out var pool))
            _nounsByTier[tierId] = pool = new List<string>();
        pool.AddRange(nouns);
        return this;
    }

    /// <summary>Nouns used when a tier has none of its own.</summary>
    public NameComposer AddFallbackNouns(params string[] nouns)
    {
        _fallbackNouns.AddRange(nouns);
        return this;
    }

    /// <summary>
    /// Composes a name for a rolled item.
    /// </summary>
    /// <remarks>
    /// The adjective comes from the item's <b>highest-magnitude</b> affix, not a random one —
    /// the name should describe what the item is mostly for. An item with no affixes, or none
    /// whose action has adjectives, gets the bare noun.
    /// </remarks>
    public string Compose(RolledItem item, IRollSource roll)
    {
        var noun = PickNoun(item.TierId, roll);
        var adjective = PickAdjective(item, roll);
        return string.IsNullOrEmpty(adjective) ? noun : $"{adjective} {noun}";
    }

    private string PickNoun(string tierId, IRollSource roll)
    {
        if (_nounsByTier.TryGetValue(tierId, out var tierPool) && tierPool.Count > 0)
            return tierPool[roll.NextInt(0, tierPool.Count - 1)];

        if (_fallbackNouns.Count > 0)
            return _fallbackNouns[roll.NextInt(0, _fallbackNouns.Count - 1)];

        return tierId;
    }

    private string PickAdjective(RolledItem item, IRollSource roll)
    {
        var best = -1;
        var bestMagnitude = float.NegativeInfinity;

        for (var i = 0; i < item.Affixes.Count; i++)
        {
            if (!_adjectivesByAction.ContainsKey(item.Affixes[i].ActionId)) continue;
            if (item.Affixes[i].Magnitude <= bestMagnitude) continue;
            bestMagnitude = item.Affixes[i].Magnitude;
            best = i;
        }

        if (best < 0) return string.Empty;

        var pool = _adjectivesByAction[item.Affixes[best].ActionId];
        return pool[roll.NextInt(0, pool.Count - 1)];
    }
}
