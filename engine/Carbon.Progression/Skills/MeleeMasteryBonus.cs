// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Progression.Skills;

/// <summary>
/// Evaluated passive weapon-mastery multipliers for a melee or bare-hand strike.
/// </summary>
public readonly record struct MeleeMasteryBonus(float DamageMultiplier, float BonusCritChance)
{
    /// <summary>The chance of the one critical roll of a strike: stats and mastery together, under the cap.</summary>
    /// <param name="statCritChance">Critical chance from the stats.</param>
    /// <param name="cap">Configured cap on critical chance.</param>
    /// <returns>The chance to roll with.</returns>
    public float TotalCritChance(float statCritChance, float cap) => MathF.Min(statCritChance + this.BonusCritChance, cap);
}
