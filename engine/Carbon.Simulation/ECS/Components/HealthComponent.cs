// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Represents standard health points (HP) for players, NPCs, and destructible entities.
/// Unmanaged struct component.
/// </summary>
/// <param name="Current">Current health value.</param>
/// <param name="Max">Maximum health capacity.</param>
public readonly record struct HealthComponent(float Current, float Max)
{
    /// <summary>
    /// Gets a value indicating whether the entity is dead (Current HP &lt;= 0).
    /// </summary>
    public bool IsDead => this.Current <= 0f;
}
