using System;
using System.Collections.Generic;

namespace StatusKit;

/// <summary>What an incoming application does, once the rules have been applied.</summary>
/// <param name="Cancellations">Existing entries to reduce, and by how much.</param>
/// <param name="RemainingStacks">Incoming stacks that survive to be applied. May be zero.</param>
public readonly record struct StatusResolution(
    IReadOnlyList<StatusCancellation> Cancellations,
    int RemainingStacks);

/// <summary>
/// Pure status-application maths. No Godot nodes, no singletons, no time.
/// </summary>
/// <remarks>
/// <see cref="Resolve"/> deliberately does <b>not</b> mutate the effect list. It computes
/// what should happen and hands it back; the caller owns applying it. That is what makes the
/// rules testable without an entity, a scene, or a network peer.
/// </remarks>
public static class StatusResolver
{
    // The first use of any kit type prints the liveness marker.
    static StatusResolver() => KitLive.Announce();

    /// <summary>
    /// Walk the target's active effects against the rules. Each incoming stack is consumed by
    /// one existing stack of any element that cancels it, cheapest-first through the list,
    /// until either the incoming application is exhausted or nothing is left to cancel it.
    /// </summary>
    public static StatusResolution Resolve(
        StatusRules rules, IReadOnlyList<IStatusStack> effects, int incoming, int stacks)
    {
        if (rules is null) throw new ArgumentNullException(nameof(rules));
        if (effects is null) throw new ArgumentNullException(nameof(effects));

        var cancellations = new List<StatusCancellation>();
        var remaining = stacks;

        for (var i = 0; i < effects.Count && remaining > 0; i++)
        {
            var effect = effects[i];
            if (effect is null || effect.Element == 0 || effect.Stacks <= 0) continue;
            if (rules.RuleFor(incoming, effect.Element) != InteractionRule.CancelStackForStack)
                continue;

            var cancel = Math.Min(remaining, effect.Stacks);
            cancellations.Add(new StatusCancellation(effect.DefId, cancel));
            remaining -= cancel;
        }

        return new StatusResolution(cancellations, remaining);
    }

    /// <summary>
    /// How an incoming element lands on a target already carrying other elements. Multiplies
    /// together every applicable amplifier, and reports which existing elements are consumed
    /// in the process.
    /// </summary>
    /// <param name="consumed">
    /// Elements whose amplifier declared <see cref="StatusAmplifier.ConsumesExisting"/>. The
    /// caller removes their stacks. Empty when nothing is spent.
    /// </param>
    public static StatusAmplifier ResolveAmplifier(
        StatusRules rules, IReadOnlyList<IStatusStack> effects, int incoming, out IReadOnlyList<int> consumed)
    {
        if (rules is null) throw new ArgumentNullException(nameof(rules));
        if (effects is null) throw new ArgumentNullException(nameof(effects));

        var damage = 1f;
        var duration = 1f;
        var spent = new List<int>();
        var applied = new HashSet<int>();

        for (var i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            if (effect is null || effect.Element == 0 || effect.Stacks <= 0) continue;

            // Each distinct element amplifies at most once, however many separate entries of
            // it the target carries. Compounding per entry would mean two sources of the same
            // setup squared the payoff — the source system took a stack *count* and returned
            // one multiplier, and that is the behaviour worth keeping.
            if (!applied.Add(effect.Element)) continue;

            var amplifier = rules.AmplifierFor(incoming, effect.Element);
            if (amplifier == StatusAmplifier.Identity) continue;

            damage *= amplifier.DamageMultiplier;
            duration *= amplifier.DurationMultiplier;
            if (amplifier.ConsumesExisting) spent.Add(effect.Element);
        }

        consumed = spent;
        return new StatusAmplifier(damage, duration, spent.Count > 0);
    }
}
