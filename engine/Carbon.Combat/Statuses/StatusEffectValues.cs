// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Components;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Combat.Statuses;

/// <summary>
/// What an effect does at one level, copied on apply, so a config reload never changes a running effect (ADR-029 D4).
/// Where the values of one application win a merge, they move whole.
/// </summary>
/// <param name="Level">The level the values were resolved at, 1 = I (ADR-036); it decides how applications merge and is
/// shown to the owner.</param>
/// <param name="ControlMask">Crowd-control flags.</param>
/// <param name="Modifiers">The multipliers.</param>
/// <param name="Pulse">The periodic damage.</param>
/// <param name="ExtinguishedByWater">Whether water removes the effect (burning).</param>
/// <param name="VisualMask">The replicated look (ADR-067).</param>
public readonly record struct StatusEffectValues(
    byte Level,
    CrowdControlMask ControlMask,
    StatusModifiers Modifiers,
    StatusPulse Pulse,
    bool ExtinguishedByWater,
    ActorVisualEffectMask VisualMask)
{
    /// <summary>Gets whether death leaves the effect in place (ADR-187 D4).</summary>
    public bool SurvivesDeath { get; init; }

    /// <summary>
    /// Gets the strength used by <see cref="StatusStacking.Strongest"/> at one level: magnitude plus the speed, damage and
    /// view reductions.
    /// </summary>
    public float Strength =>
        this.Pulse.MagnitudePerStack + (1f - this.Modifiers.MoveSpeed) + (1f - this.Modifiers.DamageDealt) + (1f - this.Modifiers.ViewRadius);
}
