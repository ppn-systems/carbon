// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Clamping helpers for <see cref="HealthComponent"/> invariants (<c>0 &lt;= Current &lt;= Max</c>).
/// </summary>
public static class HealthMath
{
    /// <summary>Creates a <see cref="HealthComponent"/> clamping <paramref name="max"/> non-negative and <paramref name="current"/> within <c>[0, max]</c>.</summary>
    /// <param name="current">Current health points.</param>
    /// <param name="max">Maximum health points.</param>
    /// <returns>The clamped health component.</returns>
    public static HealthComponent Create(float current, float max)
    {
        float clampedMax = MathF.Max(0f, max);
        return new HealthComponent(Math.Clamp(current, 0f, clampedMax), clampedMax);
    }

    /// <summary>Adds <paramref name="amount"/> to <paramref name="health"/>, clamping to <see cref="HealthComponent.Max"/>.</summary>
    /// <param name="health">Current health component.</param>
    /// <param name="amount">Non-negative heal amount.</param>
    /// <returns>The updated health component.</returns>
    public static HealthComponent Heal(in HealthComponent health, float amount) =>
        amount <= 0f
            ? health
            : new HealthComponent(MathF.Min(health.Max, health.Current + amount), health.Max);

    /// <summary>Subtracts <paramref name="amount"/> from <paramref name="health"/>, clamping at 0.</summary>
    /// <param name="health">Current health component.</param>
    /// <param name="amount">Non-negative damage amount.</param>
    /// <returns>The updated health component.</returns>
    public static HealthComponent Damage(in HealthComponent health, float amount) =>
        amount <= 0f
            ? health
            : new HealthComponent(MathF.Max(0f, health.Current - amount), health.Max);

    /// <summary>Updates <see cref="HealthComponent.Max"/> and clamps <see cref="HealthComponent.Current"/>.</summary>
    /// <param name="health">Current health component.</param>
    /// <param name="newMax">New maximum health points.</param>
    /// <param name="preserveDead">When <see langword="true"/>, keeps current health at 0.</param>
    /// <returns>The updated health component.</returns>
    public static HealthComponent WithMax(in HealthComponent health, float newMax, bool preserveDead = false)
    {
        float max = MathF.Max(0f, newMax);
        float current = preserveDead ? 0f : Math.Clamp(health.Current, 0f, max);
        return new HealthComponent(current, max);
    }

    /// <summary>Updates <see cref="HealthComponent.Max"/> and adds only any positive max growth to <see cref="HealthComponent.Current"/>.</summary>
    /// <param name="health">Current health component.</param>
    /// <param name="newMax">New maximum health points.</param>
    /// <returns>The updated health component.</returns>
    public static HealthComponent AddMaxGrowth(in HealthComponent health, float newMax)
    {
        float max = MathF.Max(0f, newMax);
        float growth = MathF.Max(0f, max - health.Max);
        return new HealthComponent(MathF.Min(max, health.Current + growth), max);
    }
}
