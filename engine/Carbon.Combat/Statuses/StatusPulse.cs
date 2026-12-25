// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>The periodic damage of one effect.</summary>
/// <param name="MagnitudePerStack">Damage per stack per pulse.</param>
/// <param name="IntervalTicks">Ticks between pulses; 0 for an effect that does not pulse.</param>
/// <param name="Lethal">Whether a pulse may take the last hit point.</param>
/// <param name="IsPercentMaxHealth">Whether <paramref name="MagnitudePerStack"/> is a fraction of the target's max health.</param>
public readonly record struct StatusPulse(float MagnitudePerStack, uint IntervalTicks, bool Lethal, bool IsPercentMaxHealth);
