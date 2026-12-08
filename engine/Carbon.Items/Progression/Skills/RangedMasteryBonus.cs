// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Progression.Skills;

/// <summary>
/// Evaluated passive mastery multipliers for a ranged bow or magic-staff attack.
/// </summary>
public readonly record struct RangedMasteryBonus(
    float DamageMultiplier,
    float ManaCostMultiplier,
    float ProjectileSpeedMultiplier,
    bool UsesSpellPower);
