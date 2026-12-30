// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Components;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Combat.Statuses;

/// <summary>What a damage pulse takes from a body (ADR-029 D5, ADR-102).</summary>
public static class StatusPulseRule
{
    /// <summary>Gets the health the pulse removes; 0 from an invulnerable or dead body.</summary>
    /// <param name="pulse">The pulse.</param>
    /// <param name="health">The body's health before it.</param>
    /// <param name="percentHealthBase">The body's <see cref="StatusEffectBuffer.PercentHealthBase"/>.</param>
    /// <param name="control">The body's crowd control.</param>
    public static float HealthTaken(in StatusPulseEvent pulse, in HealthComponent health, float percentHealthBase, CrowdControlMask control)
    {
        if (health.IsDead || (control & CrowdControlMask.Invulnerable) != 0)
        {
            return 0f;
        }

        float amount = pulse.TotalMagnitude;
        if (pulse.IsPercentMaxHealth)
        {
            // ADR-102: the event boss's maximum grows with the crowd, so its percent damage counts from a fixed base
            // and never exceeds the blow that applied it.
            amount = percentHealthBase > 0f
                ? MathF.Min(pulse.TotalMagnitude * percentHealthBase, pulse.Cap)
                : pulse.TotalMagnitude * health.Max;
        }

        return health.Current - MathF.Max(Floor(health.Current, pulse.Lethal), health.Current - amount);
    }

    /// <summary>Gets the health a pulse leaves at least: a non-lethal effect never takes the last hit point.</summary>
    /// <param name="current">Health before the pulse.</param>
    /// <param name="lethal">Whether the effect may kill.</param>
    public static float Floor(float current, bool lethal) => lethal ? 0f : MathF.Min(1f, current);
}
