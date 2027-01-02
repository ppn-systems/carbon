// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Tower;

/// <summary>Health and damage at level 1 of the tower's monsters or bosses in <c>tower.json</c>.</summary>
public sealed record TowerStrengthEntry
{
    /// <summary>Gets or sets the health.</summary>
    public float Health { get; set; }

    /// <summary>Gets or sets the damage.</summary>
    public float Damage { get; set; }
}
