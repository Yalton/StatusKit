namespace StatusKit;

/// <summary>
/// How an incoming element interacts with one already active on the same target.
/// </summary>
public enum InteractionRule
{
    /// <summary>Both persist. This is the default for any pair with no rule.</summary>
    None = 0,

    /// <summary>Each incoming stack consumes one existing stack before any of it lands.</summary>
    CancelStackForStack = 1,
}

/// <summary>
/// What an already-active element does to an incoming one's magnitude. Separate from
/// <see cref="InteractionRule"/> on purpose: a rule that <em>deletes</em> stacks and a rule
/// that <em>scales</em> a magnitude are different questions, and one table cannot express
/// both without becoming unreadable.
/// </summary>
/// <param name="DamageMultiplier">Scales the incoming status's on-apply damage burst.</param>
/// <param name="DurationMultiplier">Scales the incoming status's duration.</param>
/// <param name="ConsumesExisting">
/// If true, the incoming element consumes the existing element's stacks — the setup is spent
/// on its payoff. If false the setup survives, which lets a second application land the same
/// bonus. That is a build decision, not an oversight; see the README.
/// </param>
public readonly record struct StatusAmplifier(
    float DamageMultiplier,
    float DurationMultiplier,
    bool ConsumesExisting)
{
    public static StatusAmplifier Identity => new(1f, 1f, false);
}

/// <summary>
/// The minimum <see cref="StatusResolver"/> needs to know about one active status on a
/// target. Implement it on whatever your effect objects already are — the module never names
/// your effect type, its definition resource, or its timers.
/// </summary>
public interface IStatusStack
{
    /// <summary>Stable id of the status definition, echoed back in a cancellation so the
    /// caller knows which entry to reduce.</summary>
    string DefId { get; }

    /// <summary>Element id. Zero is reserved for "no element" and is always skipped.</summary>
    int Element { get; }

    /// <summary>Live stack count. Entries at zero or below are skipped.</summary>
    int Stacks { get; }
}

/// <summary>One entry to reduce, produced by <see cref="StatusResolver.Resolve"/>.</summary>
public readonly record struct StatusCancellation(string DefId, int Stacks);
