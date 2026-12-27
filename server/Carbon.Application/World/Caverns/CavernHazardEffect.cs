// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Application.World.Caverns;

/// <summary>Damage and status of a floor trap that was stepped on (ADR-077, ADR-194 D6).</summary>
/// <param name="Trap">The trap, or <see cref="MapPropKind.None"/>.</param>
/// <param name="Damage">Direct HP damage dealt on trigger.</param>
/// <param name="StatusEffectKey">Status effect key applied on trigger.</param>
/// <param name="StatusDurationSeconds">Base status effect duration in seconds before ward scaling.</param>
/// <param name="StatusLevel">Status effect intensity level.</param>
internal readonly record struct CavernHazardEffect(
    MapPropKind Trap,
    float Damage,
    string StatusEffectKey,
    float StatusDurationSeconds,
    byte StatusLevel)
{
    /// <summary>Gets a value indicating whether a hazard was triggered.</summary>
    public bool IsTriggered => this.Trap != MapPropKind.None;
}
