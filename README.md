# ProcGenItemKit (Godot C# addon)

Procedural affix generation for Godot 4 / C#: rolls items as
**trigger + condition + action** triples with magnitudes scaled by how hard the
trigger is to satisfy, names them from what they actually do, and fuses two into
one.

Dependency-free, and Godot-free in fact — nothing here has `using Godot`.

## Files

| File | Role |
|------|------|
| `AffixTypes.cs` | `IRollSource`, `TriggerDef`, `ConditionDef`, `ActionDef`, `QualityTier`, `RolledAffix`, `RolledItem`, `RollSettings`. |
| `ItemRoller.cs` | `ItemRoller` — the roll itself. |
| `NameComposer.cs` | Builds a readable name from the rolled content. |
| `ItemFusion.cs` | Combines two rolled items into one. |
| `KitLive.cs` | Prints the `[ProcGenItemKit] live` marker once per process. |

No `Log.cs`: the only output is the one-time liveness marker.

## The idea

An affix is not a stat line. It is **when**, **if**, and **what**:

```
on kill    ·  while below half health  ·  ignite    (magnitude 4.2)
on attach  ·  —                        ·  +damage   (magnitude 7.1, permanent)
```

Three small authored tables produce combinatorial variety, and adding one new
action multiplies with every trigger you already have rather than adding one item.

Everything is caller-defined string ids. The module never knows what "on kill" or
"ignite" mean, which is what lets the same roller produce weapon mods, character
perks or ship parts.

## Install

```bash
git submodule add git@repo.billbert.co:artifactory/ProcGenItemKit.git addons/ProcGenItemKit
```

Submodule only: do not copy or edit the kit's files. If you already committed the
folder inline, `git rm -r --cached addons/ProcGenItemKit` first; `git submodule add`
refuses a path that is already in the index.

## Wiring

No autoload and no setup step. Wrap your random source once, then build a roller
and a name composer from your own affix lists:

```csharp
using Godot;
using ProcGenItemKit;

public partial class LootForge : Node
{
    private sealed class GodotRolls : IRollSource
    {
        private readonly RandomNumberGenerator _rng = new();
        public int NextInt(int min, int max) => _rng.RandiRange(min, max);
        public float NextFloat(float min, float max) => _rng.RandfRange(min, max);
    }

    private readonly GodotRolls _rolls = new();
    private readonly ItemRoller _roller = new(   // prints "[ProcGenItemKit] live" once
        new[] { new TriggerDef("on_hit", PowerMultiplier: 2f, Weight: 10) },
        new[] { new ConditionDef("while_low_health", Weight: 10, PowerMultiplier: 1.5f) },
        new[] { new ActionDef("ignite", Weight: 10) });
    private readonly NameComposer _names = new NameComposer()
        .AddAdjectives("ignite", "Scorching")
        .AddNouns("rare", "Module");

    public void Forge()
    {
        var item = _roller.Roll(new QualityTier("rare", MinValue: 2f, MaxValue: 5f, MinAffixes: 1, MaxAffixes: 1), _rolls);
        GD.Print(_names.Compose(item, _rolls));
    }
}
```

Running the game prints `[ProcGenItemKit] live` once, when the first kit object
is created or `ItemFusion` is first used. The kit has no Godot dependency, so it
writes the marker with `System.Console.WriteLine`, which lands on the same
stdout as `GD.Print`.

## Setup

Install the submodule (see Install). No autoload, no scene.

Wrap your generator once:

```csharp
public sealed class GodotRolls : IRollSource
{
    private readonly RandomNumberGenerator _rng;
    public GodotRolls(RandomNumberGenerator rng) => _rng = rng;
    public int NextInt(int min, int max) => _rng.RandiRange(min, max);
    public float NextFloat(float min, float max) => _rng.RandfRange(min, max);
}
```

Seed it per run and the loot is reproducible — which is what lets you ship
"same seed, same items" and debug a report of a broken drop.

## API

```csharp
using ProcGenItemKit;

var triggers = new[]
{
    new TriggerDef("on_attach", PowerMultiplier: 1.8f, Weight: 10, IsPermanent: true),
    new TriggerDef("on_hit",    PowerMultiplier: 2.2f, Weight: 10),
    new TriggerDef("on_kill",   PowerMultiplier: 1.4f, Weight: 6),
};
var conditions = new[] { new ConditionDef("while_low_health", Weight: 10, PowerMultiplier: 1.5f) };
var actions = new[]
{
    new ActionDef("ignite", Weight: 10),
    new ActionDef("add_damage", Weight: 10, IsStatModifier: true),
};

var roller = new ItemRoller(triggers, conditions, actions, RollSettings.Default);
var rare = new QualityTier("rare", MinValue: 2f, MaxValue: 5f, MinAffixes: 2, MaxAffixes: 3);

RolledItem item = roller.Roll(rare, rolls);
string name = composer.Compose(item, rolls);     // "Scorching Module"
```

Then interpret the ids yourself — the module has produced a plan, not an effect.

## Design notes

**The trigger multiplier is the balance lever.** An effect that fires on every
shot is worth less than one that fires on a multikill, so magnitude is scaled by
the trigger. Keep constant triggers below 1.5 and rare ones above 2.

**Permanent versus active is what gives items presence.** Around half of affixes
being standing modifiers rather than fired effects means an item does something
while nothing is happening. `RollSettings.PermanentChance` controls it.

**Stat modifiers are suppressed on active triggers, never excluded.** "On kill,
+5 damage briefly" is a fine affix occasionally and a boring one always, so its
weight is scaled by `StatModWeightMultiplierOnActive` — and floored at 1, so it
stays possible and therefore interesting when it appears.

**Names come from the strongest affix.** Most affix systems generate mechanics
and leave the copy to a human, so items end up called "Rare Module #4". Naming
from the rolled content means the name carries information and players learn to
read it.

**Fusion must be able to lose something.** An unconditional merge of every affix
produces one item that invalidates the whole system. The result tier's affix
ceiling caps it, and affixes are drawn *alternately* from each parent so a fusion
reads as a combination rather than as the better item with extra steps.

**Duplicate effects merge instead of taking two slots**, folding `stackBonus` of
the weaker magnitude into the stronger — so fusing two similar items concentrates
rather than wasting a slot. The *condition* is deliberately not part of effect
identity: "on hit, ignite" and "on hit, while airborne, ignite" are the same
effect with different uptime.

> ⚠ **`new RollSettings()` is not the defaults.** A record struct's parameterless
> constructor does not run the primary constructor, so it zeroes every field and
> produces a roller that never rolls a condition or a permanent affix. Use
> `RollSettings.Default`. `ItemRoller` defends against being handed the zeroed
> value, and the demo asserts it — this cost a real debugging round.

## Porting caveats

Coupling-cut of `Astracide/Autoload/GameManager/Scripts/ModuleGeneration/`
(4,264 lines across 5 files). Heavily reduced and generalised.

- **Every game-specific enum was replaced with a caller-defined string id.** The
  source keyed on `TriggerType`, `ConditionType`, `ModuleActionType`,
  `PlayerStatType`, `WeaponStat`, `StatusType`, `ResourceType`, `EffectType`,
  `QualityTier`, `DurationType`, `ApplyTo` and `SpawnLocation`. That vocabulary
  is Astracide's game design, not a system.
- **`ModuleValueDatabase` was left behind.** It is a `Node` holding twelve
  exported `.tres` arrays of per-type value ranges plus twelve named trigger
  multipliers. Its *shape* survives as `TriggerDef.PowerMultiplier` and
  `QualityTier`'s range; its *contents* are yours to author.
- **`ModuleGenerator` (2,288 lines) contributed its roll structure, not its
  code.** It also references `LootManager`, `ShopManager`, `TriggerActionValidation`,
  `PackedScene` spawn payloads and a `FriendlyEntityIds` list. The knobs that
  survived are the three in `RollSettings`, which were the interesting part:
  `ConditionChance`, `PermanentTriggerChance` and the stat-mod weight multiplier.
- **`ModuleNameGenerator` → `NameComposer`.** The source keyed adjective profiles
  off three separate enums with separate lookups, plus hardcoded Legendary and
  Forgotten name pools and model-mesh entries. One pool keyed by action id does
  the same job.
- **`ModuleDescriptionGenerator` (488 lines) was left behind entirely.** It
  composes prose from the same game-specific enums — pluralisation, stat display
  names, percentage-versus-flat formatting per stat type. None of that survives
  the loss of the vocabulary. Write yours against the rolled ids; it is the
  easiest of the four to rebuild.
- **`ModuleFusionManager` (772 lines) → `ItemFusion` (one method).** The source
  handles inventory, UI, cost, registry lookups and validation. The rule
  underneath is which affixes survive.
- **`RandomNumberGenerator` → `IRollSource`.** Keeps the module Godot-free and
  lets the demo script exact rolls, which is how all 29 assertions here are exact
  rather than statistical.

**Not covered:** the source validated that a rolled trigger/action pair actually
makes sense together (`TriggerActionValidation`) — "on wave complete, apply
knockback to target" has no target. This module will happily roll it. That check
needs your vocabulary, and it is the first thing to add on top.

## Provenance

Extracted from `Astracide/Autoload/GameManager/Scripts/ModuleGeneration/`, the
largest single-purpose system in the gameplay survey and the one the catalog
rated Cost 5. The estimate was right that the roller extracts and the vocabulary
does not. What the catalog did not anticipate is how much of the 4,264 lines was
vocabulary: the portable mechanism is under 400.
