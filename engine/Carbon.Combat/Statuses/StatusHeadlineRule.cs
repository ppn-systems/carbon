// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>
/// Picks the headline of an effect: its magnitude, else the first multiplier that is not 1. The server sends that number
/// and the client words it, so both ask here.
/// </summary>
public static class StatusHeadlineRule
{
    /// <summary>Gets the headline of an effect with these numbers.</summary>
    /// <param name="magnitude">Damage per stack per pulse.</param>
    /// <param name="modifiers">The multipliers.</param>
    public static StatusHeadline Of(float magnitude, in StatusModifiers modifiers) =>
        magnitude > 0f ? StatusHeadline.Magnitude
        : modifiers.MoveSpeed != 1f ? StatusHeadline.MoveSpeed
        : modifiers.DamageDealt != 1f ? StatusHeadline.DamageDealt
        : modifiers.ViewRadius != 1f ? StatusHeadline.ViewRadius
        : modifiers.HealthRegen != 1f ? StatusHeadline.HealthRegen
        : modifiers.StaminaRegen != 1f ? StatusHeadline.StaminaRegen
        : StatusHeadline.None;
}
