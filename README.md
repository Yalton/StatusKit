# StatusKit (Godot C# addon)

Element-vs-element status interaction for Godot 4 / C#: which statuses annihilate
each other on arrival, which amplify each other, and a re-application cooldown so
a fast damage source cannot stun-lock. The whole rule matrix lives in one object
you can read top to bottom.

Dependency-free, and entirely Godot-free in fact — nothing in the module has
`using Godot`. It is plain C# that happens to ship as an addon.

## Files

| File | Role |
|------|------|
| `StatusTypes.cs` | `InteractionRule`, `StatusAmplifier`, `IStatusStack` seam, `StatusCancellation`. |
| `StatusRules.cs` | `StatusRules` — the cancellation + amplifier matrix. |
| `StatusResolver.cs` | Pure `Resolve()` and `ResolveAmplifier()`, plus `StatusResolution`. |
| `ElementIcdLanes.cs` | Per-(attacker, element) re-application cooldown lanes. |
| `ElementalPreset.cs` | A worked Fire/Ice/Shock/Wet rule set, as an example. |
| `KitLive.cs` | Prints the `[StatusKit] live` marker once per process. |

No `Log.cs`: the only output is the one-time liveness marker. Same call as `DamageKit` and `RngKit`.

## Install

```bash
git submodule add git@repo.billbert.co:artifactory/StatusKit.git addons/StatusKit
```

Submodule only: do not copy or edit the kit's files. If you already committed the
folder inline, `git rm -r --cached addons/StatusKit` first; `git submodule add`
refuses a path that is already in the index.

## Wiring

No autoload and no setup step. Define your element ids, build the rules once,
and resolve each status application against the target's current effects:

```csharp
using System.Collections.Generic;
using Godot;
using StatusKit;

public partial class StatusTarget : Node
{
    private const int Bleed = 1, Poison = 2, Corrode = 3;

    private static readonly StatusRules Rules = new StatusRules()   // prints "[StatusKit] live" once
        .SetMutualCancellation(Bleed, Corrode, InteractionRule.CancelStackForStack);

    private readonly List<IStatusStack> _effects = new();

    public void ApplyPoison(int stacks)
    {
        var resolution = StatusResolver.Resolve(Rules, _effects, Poison, stacks);
        GD.Print($"{resolution.RemainingStacks} poison stacks land");
    }
}
```

Running the game prints `[StatusKit] live` once, when the first kit object is
created or `StatusResolver` or `ElementalPreset` is first used. The kit has no
Godot dependency, so it writes the marker with `System.Console.WriteLine`, which
lands on the same stdout as `GD.Print`.

## Setup

No autoload, no scene. Install the submodule (see Install).

Elements are plain `int` ids that **you** define — the module never names Fire or
Ice. `0` is reserved for "no element" and is always skipped.

```csharp
public static class MyElements
{
    public const int None = 0, Bleed = 1, Poison = 2, Corrode = 3;
}
```

Implement `IStatusStack` on whatever effect object you already have:

```csharp
public sealed class ActiveEffect : IStatusStack
{
    public string DefId => Definition.Id;
    public int Element => Definition.Element;
    public int Stacks { get; set; }
    // ...your timers, replication, magnitude scaling, whatever
}
```

## API

```csharp
using StatusKit;

// Once, at startup.
var rules = new StatusRules()
    .SetMutualCancellation(MyElements.Bleed, MyElements.Corrode, InteractionRule.CancelStackForStack)
    .SetAmplifier(MyElements.Poison, MyElements.Bleed,
                  new StatusAmplifier(DamageMultiplier: 2f, DurationMultiplier: 1f,
                                      ConsumesExisting: false));

// Per application.
var resolution = StatusResolver.Resolve(rules, target.Effects, MyElements.Poison, stacks: 2);
foreach (var cancellation in resolution.Cancellations)
    target.RemoveStacks(cancellation.DefId, cancellation.Stacks);

if (resolution.RemainingStacks > 0)
{
    var amp = StatusResolver.ResolveAmplifier(rules, target.Effects, MyElements.Poison, out var consumed);
    foreach (var element in consumed) target.RemoveAllStacksOf(element);
    target.Apply(MyElements.Poison, resolution.RemainingStacks,
                 damage: baseDamage * amp.DamageMultiplier,
                 duration: baseDuration * amp.DurationMultiplier);
}
```

Gate the *status* application — never the damage — behind a lane:

```csharp
if (lanes.TryApply(attackerId, MyElements.Poison, nowSeconds, icdSeconds: 0.5))
    ApplyStatus();          // damage was already dealt, unconditionally
```

## Design notes

**Cancellation and amplification are two tables, not one.** A rule that *deletes*
stacks and a rule that *scales* a magnitude are different questions. Forcing both
through one matrix makes it unreadable, and one of the two ends up expressed as
special cases inside the applicator — which is exactly what makes status systems
impossible to reason about.

**`Resolve` mutates nothing.** It returns what should happen; the caller applies
it. That is what makes the rules testable without an entity, a scene tree or a
network peer — all 32 assertions in the demo run headless in milliseconds.

**Cancellation is not automatic in both directions.** `SetCancellation` registers
one direction; `SetMutualCancellation` registers both. Making it implicit would
hide the asymmetric cases where A counters B but B does not counter A.

**One amplifier per distinct element.** However many separate entries of an
element a target carries, it amplifies once. Compounding per entry would let two
sources of the same setup square the payoff.

**`MayShareSource` is the single source of truth for "can these two ride the same
attack".** Reduce both your build-time validation and your runtime resolution to
it, and a pair can never be buildable-but-cancelling, or refused-but-harmless.

**Direct damage must never go through `ElementIcdLanes`.** The lane gates the
status stack only. Putting hit damage behind it turns a full-auto weapon into a
single-shot one.

## Porting caveats

Coupling-cut of `sundering/Scripts/Gameplay/Status/`. Substantially reshaped, not
a straight copy.

- **`Element` enum → caller-defined `int` ids.** The source compiled in
  Fire/Ice/Shock/Wet. `ElementalPreset` reproduces those exact rules and their
  reasoning through the public API, as an example; nothing else refers to them.
- **`ActiveEffect` → `IStatusStack`.** The source read the game's own effect
  class, which carries an `EffectDef` resource, replication timers, client
  failsafe counters and per-victim attenuation. The resolver needs three fields.
- **`StatusInteractionTable` static → `StatusRules` instance.** A static matrix
  cannot hold a vocabulary the module does not own.
- **`StatusCore.ResolveWet` → the general amplifier table.** The source hardcoded
  three branches (Shock-on-wet, Ice-on-wet, everything else). Those are now rows
  in `ElementalPreset`, and the mechanism takes any pair.
- **⚠ One behaviour changed deliberately.** `ResolveWet` took a wet stack *count*
  and returned one multiplier regardless. The generalized version iterates
  effect entries, which would have compounded when a target carried two entries
  of the same element — ×9 instead of ×3. It now applies each distinct element
  once, matching the original. The demo asserts it.
- **`ElementMaterialTable`, `SpawnElementTable` and `StatusMapOps` were left
  behind.** All three key off `DestructibleTileMap.Material` — sundering's
  falling-sand terrain simulation. `StatusMapOps` also reaches into autoloads,
  entity types and world-space cell maths. There is no version of those that is
  portable; a game with destructible terrain wants to write its own against this
  module's rules.
- **`StatusApplicator`, `StatusGlow` and `FattenApplicator` were left behind.**
  The applicator is the node half that owns effect lists and replication;
  `StatusGlow` is presentation; `FattenApplicator` is a specific effect. This
  module is the decision layer only.
- **`ElementIcdLanes` gained `ForgetAttacker` and `TrackedLanes`.** The original
  had only `Reset()`, which meant lanes accumulated one per attacker until a
  round ended. This library has shipped that leak before.
- **`byte element` → `int element`.** The lane API took a byte because the source
  enum fit in one. Caller-defined ids should not inherit that ceiling.

## Provenance

Extracted from `sundering/Scripts/Gameplay/Status/` — `StatusCore.cs`,
`ElementIcdLanes.cs` and `StatusInteractionTable.cs`. The design reasoning
preserved in `ElementalPreset`'s doc comments (why Wet counters Fire, why Shock
does not consume Wet, why Ice/Wet is an amplifier and not a cancellation) came
through several playtests and is worth reading before inventing your own matrix.
