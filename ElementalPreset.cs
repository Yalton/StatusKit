namespace StatusKit;

/// <summary>
/// A worked example: the four-element vocabulary and rule set this module was extracted
/// from, expressed entirely through the public API. Copy it, edit it, or ignore it — nothing
/// else in the module refers to these ids.
/// </summary>
/// <remarks>
/// It is here because an empty <see cref="StatusRules"/> does not show you what a good matrix
/// looks like, and because the reasoning behind these particular rules survived several
/// playtests and is worth reading before you invent your own.
/// </remarks>
public static class ElementalPreset
{
    // The first use of any kit type prints the liveness marker.
    static ElementalPreset() => KitLive.Announce();

    public const int None = 0;
    public const int Fire = 1;
    public const int Ice = 2;
    public const int Shock = 3;

    /// <summary>The setup element. Does nothing alone; makes the next element land harder.</summary>
    public const int Wet = 4;

    /// <summary>Shock burst-damage multiplier on a wet target.</summary>
    public const float ShockConductiveDamageMultiplier = 3f;

    /// <summary>Shock stun-duration multiplier on a wet target.</summary>
    public const float ShockConductiveDurationMultiplier = 1.5f;

    /// <summary>Freeze duration multiplier on a wet target — a wet target freezes solid.</summary>
    public const float IceWetDurationMultiplier = 2f;

    /// <summary>
    /// Builds the rule set:
    /// <list type="bullet">
    /// <item>Fire ↔ Ice cancel stack-for-stack, both directions.</item>
    /// <item>Fire ↔ Wet cancel stack-for-stack, both directions — water boils off and the
    /// burn does not take, so Wet is a real counter to Fire as well as a setup for Shock.
    /// That cost is what makes carrying it a choice.</item>
    /// <item>Shock on Wet: ×3 damage, ×1.5 duration, and the Wet <b>survives</b>. Electricity
    /// does not dry you off, and a setup that outlives its own payoff lets a longer sequence
    /// land two shocks — a build, not a bug.</item>
    /// <item>Ice on Wet: ×2 duration and the Wet <b>is consumed</b> — the water is now ice.
    /// Deliberately an amplifier and not a cancellation: a cancel rule would delete the
    /// freeze, and a wet target freezing solid is the whole point.</item>
    /// <item>Shock coexists with everything else, so it never needs a cancellation row.</item>
    /// </list>
    /// </summary>
    public static StatusRules BuildRules() => new StatusRules()
        .SetMutualCancellation(Fire, Ice, InteractionRule.CancelStackForStack)
        .SetMutualCancellation(Fire, Wet, InteractionRule.CancelStackForStack)
        .SetAmplifier(Shock, Wet, new StatusAmplifier(
            ShockConductiveDamageMultiplier, ShockConductiveDurationMultiplier, ConsumesExisting: false))
        .SetAmplifier(Ice, Wet, new StatusAmplifier(
            1f, IceWetDurationMultiplier, ConsumesExisting: true));
}
