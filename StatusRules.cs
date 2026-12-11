using System.Collections.Generic;

namespace StatusKit;

/// <summary>
/// The whole element-vs-element matrix in one object: which pairs annihilate, and which
/// amplify. Build one at startup, share it, treat it as read-only afterwards.
/// </summary>
/// <remarks>
/// An instance rather than a static table, because the element vocabulary belongs to the
/// game, not to this module. The source project had Fire/Ice/Shock/Wet compiled in;
/// <see cref="ElementalPreset"/> reproduces those rules as an example you can copy or
/// discard.
/// <para>
/// Keep the matrix in one place. Its readability is the feature — a status system whose
/// rules are scattered across the applicators that implement them cannot be reasoned about.
/// </para>
/// </remarks>
public sealed class StatusRules
{
    /// <summary>Creates one. The first kit object in a process prints the liveness marker.</summary>
    public StatusRules() => KitLive.Announce();

    private readonly Dictionary<(int Incoming, int Existing), InteractionRule> _cancellations = new();
    private readonly Dictionary<(int Incoming, int Existing), StatusAmplifier> _amplifiers = new();

    /// <summary>
    /// Register a cancellation rule. Not commutative — register both directions explicitly if
    /// the pair should annihilate whichever way round it arrives. That is deliberate: making
    /// it automatic hides the asymmetric cases, where A counters B but B does not counter A.
    /// </summary>
    public StatusRules SetCancellation(int incoming, int existing, InteractionRule rule)
    {
        _cancellations[(incoming, existing)] = rule;
        return this;
    }

    /// <summary>Register both directions of a symmetric cancellation.</summary>
    public StatusRules SetMutualCancellation(int a, int b, InteractionRule rule) =>
        SetCancellation(a, b, rule).SetCancellation(b, a, rule);

    /// <summary>Register how <paramref name="existing"/> on a target amplifies
    /// <paramref name="incoming"/>.</summary>
    public StatusRules SetAmplifier(int incoming, int existing, StatusAmplifier amplifier)
    {
        _amplifiers[(incoming, existing)] = amplifier;
        return this;
    }

    public InteractionRule RuleFor(int incoming, int existing) =>
        _cancellations.TryGetValue((incoming, existing), out var rule) ? rule : InteractionRule.None;

    public StatusAmplifier AmplifierFor(int incoming, int existing) =>
        _amplifiers.TryGetValue((incoming, existing), out var amp) ? amp : StatusAmplifier.Identity;

    /// <summary>
    /// May these two elements ride the same attack and both land? True only when neither
    /// direction cancels — a pair that annihilates on arrival is charged-for-nothing, so a
    /// builder should refuse it rather than let the player pay for a wash.
    /// </summary>
    /// <remarks>
    /// This answers only "do these annihilate each other". It does not consider the same
    /// element twice: that case is swallowed by <see cref="ElementIcdLanes"/> instead, and a
    /// caller must test identity itself. Reducing both a builder's validation and the runtime
    /// resolver to this one method is what stops a pair being buildable-but-cancelling.
    /// </remarks>
    public bool MayShareSource(int a, int b) =>
        RuleFor(a, b) == InteractionRule.None && RuleFor(b, a) == InteractionRule.None;
}
