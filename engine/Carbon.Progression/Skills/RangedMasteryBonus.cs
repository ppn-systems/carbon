// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Skills;

/// <summary>
/// Evaluated passive mastery multipliers for a ranged bow or magic-staff attack.
/// </summary>
public readonly record struct RangedMasteryBonus(
    float DamageMultiplier,
    float ManaCostMultiplier,
    float ProjectileSpeedMultiplier,
    bool UsesSpellPower)
{
    /// <summary>Gets the mana one shot costs a character with this mastery.</summary>
    /// <param name="attackManaCost">The mana cost of the weapon.</param>
    /// <returns>The mana the shot takes.</returns>
    public float ShotManaCost(float attackManaCost) => attackManaCost * this.ManaCostMultiplier;
}
