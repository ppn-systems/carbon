// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;

namespace Carbon.Progression.Characters;

/// <summary>The defence a character's stats give against a hit, on the curves of <see cref="MitigationConfig"/>.</summary>
public static class MitigationRules
{
    /// <summary>
    /// Mitigates a hit of <paramref name="rawDamage"/> by the defender's defense or magic resist against an attacker of
    /// <paramref name="attackerLevel"/>. Any positive hit deals at least 1.
    /// </summary>
    /// <param name="mitigation">The curves.</param>
    /// <param name="rawDamage">Incoming damage.</param>
    /// <param name="kind">Damage kind.</param>
    /// <param name="stats">Defender stats.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <returns>Damage after mitigation.</returns>
    public static float Mitigate(this MitigationConfig mitigation, float rawDamage, DamageKind kind, in DerivedCharacterStats stats, int attackerLevel)
    {
        ArgumentNullException.ThrowIfNull(mitigation);
        if (!(rawDamage > 0f))
        {
            return 0f;
        }

        float reduction = kind == DamageKind.Magical
            ? mitigation.Magical.Evaluate(stats.MagicResist, attackerLevel)
            : mitigation.Physical.Evaluate(stats.Defense, attackerLevel);
        return MathF.Max(1f, rawDamage * (1f - reduction));
    }

    /// <summary>Gets the defender's dodge chance against an attacker of <paramref name="attackerLevel"/>.</summary>
    /// <param name="mitigation">The curves.</param>
    /// <param name="stats">Defender stats.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <returns>Dodge chance in <c>[0, evasion cap]</c>.</returns>
    public static float GetEvasionChance(this MitigationConfig mitigation, in DerivedCharacterStats stats, int attackerLevel)
    {
        ArgumentNullException.ThrowIfNull(mitigation);
        return mitigation.Evasion.Evaluate(stats.Evasion, attackerLevel);
    }
}
