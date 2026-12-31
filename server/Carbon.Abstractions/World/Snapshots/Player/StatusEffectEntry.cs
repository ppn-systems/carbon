// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>
/// One active status effect of the local player, dispatched as <c>StatusEffectsChangedEvent</c> to the owner only (ADR-029 D9).
/// </summary>
/// <param name="EffectId">Wire id from <c>status_effects.json</c>.</param>
/// <param name="Stacks">Current stacks (severity for derived effects).</param>
/// <param name="RemainingMs">Remaining milliseconds; 0 while a derived condition holds.</param>
/// <param name="DurationMs">Full duration of the latest application in milliseconds; 0 for derived effects.</param>
/// <param name="Magnitude">Damage per pulse (all stacks) for damage effects, otherwise the effect's multiplier.</param>
/// <param name="SourceKind">What applied it (<c>StatusSource</c> byte).</param>
/// <param name="SourceId">Source detail: the monster archetype id, or 0.</param>
/// <param name="Level">Effect level (amplifier), 1 = I (ADR-036).</param>
public readonly record struct StatusEffectEntry(
    ushort EffectId,
    byte Stacks,
    uint RemainingMs,
    uint DurationMs,
    float Magnitude,
    byte SourceKind,
    ushort SourceId,
    byte Level = 1);
