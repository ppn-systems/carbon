// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses;

/// <summary>The multipliers one effect puts on its owner; 1 leaves a number as it is.</summary>
/// <param name="MoveSpeed">Movement speed.</param>
/// <param name="HealthRegen">Out-of-combat health regeneration.</param>
/// <param name="StaminaRegen">Stamina regeneration.</param>
/// <param name="DamageDealt">Damage the owner deals (weakness).</param>
/// <param name="ViewRadius">The owner's view radius (blindness).</param>
public readonly record struct StatusModifiers(
    float MoveSpeed,
    float HealthRegen,
    float StaminaRegen,
    float DamageDealt,
    float ViewRadius)
{
    /// <summary>Gets the modifiers that change nothing.</summary>
    public static StatusModifiers None => new(1f, 1f, 1f, 1f, 1f);
}
