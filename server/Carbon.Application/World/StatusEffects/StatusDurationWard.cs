// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Enchanting;

namespace Carbon.Application.World.StatusEffects;

/// <summary>
/// How much shorter the poison, burn and frost statuses a monster applies to a player last (ADR-052 ward lines), as
/// fractions <c>0..0.6</c> summed over every worn piece (never immunity). <see langword="default"/> shortens nothing.
/// </summary>
/// <param name="Poison">Reduction of <c>poisoned</c>.</param>
/// <param name="Burn">Reduction of <c>burning</c>.</param>
/// <param name="Frost">Reduction of <c>frostbite</c> and <c>slowed</c>.</param>
internal readonly record struct StatusDurationWard(float Poison, float Burn, float Frost)
{
    private const float MaxReduction = 0.6f;

    /// <summary>Builds the ward of a player's enchant profile.</summary>
    /// <param name="profile">Enchant profile.</param>
    /// <returns>The ward.</returns>
    public static StatusDurationWard Of(in EnchantProfile profile) => new(
        Math.Clamp(profile.Fraction(EnchantEffect.PoisonWardPercent), 0f, MaxReduction),
        Math.Clamp(profile.Fraction(EnchantEffect.BurnWardPercent), 0f, MaxReduction),
        Math.Clamp(profile.Fraction(EnchantEffect.FrostWardPercent), 0f, MaxReduction));

    /// <summary>Gets the duration multiplier of the status <paramref name="key"/>.</summary>
    /// <param name="key">Status key.</param>
    /// <returns><c>1</c> minus the matching reduction.</returns>
    public float ScaleFor(string key) => key switch
    {
        StatusEffectKeys.Poisoned => 1f - this.Poison,
        "burning" => 1f - this.Burn,
        "frostbite" or "slowed" => 1f - this.Frost,
        _ => 1f,
    };
}
