// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Progression;

/// <summary>
/// Evaluated passive weapon-mastery multipliers for a melee or bare-hand strike.
/// </summary>
public readonly record struct MeleeMasteryBonus(float DamageMultiplier, float BonusCritChance);
