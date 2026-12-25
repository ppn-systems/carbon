// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>Which number of an effect is the one shown to its owner (ADR-029 D9).</summary>
public enum StatusHeadline : byte
{
    /// <summary>The effect changes no number.</summary>
    None = 0,

    /// <summary>The damage of its pulses.</summary>
    Magnitude = 1,

    /// <summary>Movement speed.</summary>
    MoveSpeed = 2,

    /// <summary>Damage dealt.</summary>
    DamageDealt = 3,

    /// <summary>View radius.</summary>
    ViewRadius = 4,

    /// <summary>Health regeneration.</summary>
    HealthRegen = 5,

    /// <summary>Stamina regeneration.</summary>
    StaminaRegen = 6,
}
