using System.Collections.Generic;
using System.Linq;

namespace StatusKit;

/// <summary>
/// Per-target element re-application cooldown lanes. A persistent damage source hits many
/// times a second; without a gate that is a permanent damage-over-time or a stun-lock. One
/// status application is allowed per (attacker, element) lane per interval.
/// </summary>
/// <remarks>
/// <b>Direct damage must never be routed through this.</b> Gate only the status-stack
/// application — putting hit damage behind the same lane turns a full-auto weapon into a
/// single-shot one.
/// <para>
/// Times are <c>double</c> rather than <c>float</c>: a float mantissa erodes millisecond
/// precision after roughly 4.7 hours of uptime, which is well inside a long session.
/// </para>
/// </remarks>
public sealed class ElementIcdLanes
{
    /// <summary>Creates one. The first kit object in a process prints the liveness marker.</summary>
    public ElementIcdLanes() => KitLive.Announce();

    private readonly Dictionary<(int AttackerId, int Element), double> _lastApply = new();

    /// <summary>
    /// True — and stamps the lane — if this attacker may apply this element now. False if the
    /// lane is still cooling, in which case nothing is stamped and the caller should drop the
    /// status application (but not the damage).
    /// </summary>
    public bool TryApply(int attackerId, int element, double nowSeconds, double icdSeconds)
    {
        var key = (attackerId, element);
        if (_lastApply.TryGetValue(key, out var last) && nowSeconds - last < icdSeconds)
            return false;

        _lastApply[key] = nowSeconds;
        return true;
    }

    /// <summary>Drops every lane belonging to one attacker. Call when that attacker
    /// despawns, or the table grows one entry per attacker for the process lifetime.</summary>
    public void ForgetAttacker(int attackerId)
    {
        var stale = _lastApply.Keys.Where(key => key.AttackerId == attackerId).ToList();
        foreach (var key in stale) _lastApply.Remove(key);
    }

    /// <summary>Live lane count, so a consumer can assert the table is not growing without
    /// bound.</summary>
    public int TrackedLanes => _lastApply.Count;

    /// <summary>Death or round-reset lifecycle: drop every lane.</summary>
    public void Reset() => _lastApply.Clear();
}
