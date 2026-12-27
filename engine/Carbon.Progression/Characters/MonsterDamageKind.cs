// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.Progression.Characters;

/// <summary>Which rating mitigates a monster's blow, one rule for the game and the balance report (ADR-021 D4).</summary>
public static class MonsterDamageKind
{
    /// <summary>A caster's spells and bolts are magical; everything else a monster does is physical.</summary>
    /// <param name="casts">Whether the monster casts.</param>
    /// <param name="kind">The attack it strikes with.</param>
    /// <returns>The damage kind.</returns>
    public static DamageKind Of(bool casts, AttackKind kind) =>
        casts && kind is AttackKind.Spell or AttackKind.Projectile ? DamageKind.Magical : DamageKind.Physical;
}
