// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Damage and status-effect payload for a triggered subterranean floor hazard (ADR-077).
/// </summary>
/// <param name="Kind">Triggered hazard kind.</param>
/// <param name="Damage">Direct HP damage dealt on trigger.</param>
/// <param name="StatusEffectKey">Status effect key applied on trigger.</param>
/// <param name="StatusDurationSeconds">Base status effect duration in seconds before ward scaling.</param>
/// <param name="StatusLevel">Status effect intensity level.</param>
internal readonly record struct CavernHazardEffect(
    CavernHazardKind Kind,
    float Damage,
    string StatusEffectKey,
    float StatusDurationSeconds,
    byte StatusLevel)
{
    /// <summary>Gets a value indicating whether a hazard was triggered.</summary>
    public bool IsTriggered => this.Kind != CavernHazardKind.None;
}
