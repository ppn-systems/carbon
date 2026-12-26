// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Serialization;
using Carbon.Progression.Characters;

namespace Carbon.Progression.Config;

/// <summary>Diminishing-returns curves for defense, magic resist and evasion, and the defence they give.</summary>
public sealed class MitigationConfig
{
    /// <summary>Gets the defense curve (physical hits).</summary>
    [JsonInclude]
    public MitigationCurve Physical { get; internal set; } = new();

    /// <summary>Gets the magic resist curve (magical hits).</summary>
    [JsonInclude]
    public MitigationCurve Magical { get; internal set; } = new();

    /// <summary>Gets the evasion curve (dodge chance against any hit).</summary>
    [JsonInclude]
    public MitigationCurve Evasion { get; internal set; } = new() { K = 100f, PerAttackerLevel = 2f, Cap = 0.3f };

    /// <summary>
    /// Mitigates a hit of <paramref name="rawDamage"/> by the defender's defense or magic resist against an attacker of
    /// <paramref name="attackerLevel"/>. Any positive hit deals at least 1.
    /// </summary>
    /// <param name="rawDamage">Incoming damage.</param>
    /// <param name="kind">Damage kind.</param>
    /// <param name="stats">Defender stats.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <returns>Damage after mitigation.</returns>
    public float Mitigate(float rawDamage, DamageKind kind, in DerivedCharacterStats stats, int attackerLevel)
    {
        if (!(rawDamage > 0f))
        {
            return 0f;
        }

        float reduction = kind == DamageKind.Magical
            ? this.Magical.Evaluate(stats.MagicResist, attackerLevel)
            : this.Physical.Evaluate(stats.Defense, attackerLevel);
        return MathF.Max(1f, rawDamage * (1f - reduction));
    }

    /// <summary>Gets the defender's dodge chance against an attacker of <paramref name="attackerLevel"/>.</summary>
    /// <param name="stats">Defender stats.</param>
    /// <param name="attackerLevel">Attacker level.</param>
    /// <returns>Dodge chance in <c>[0, evasion cap]</c>.</returns>
    public float GetEvasionChance(in DerivedCharacterStats stats, int attackerLevel) =>
        this.Evasion.Evaluate(stats.Evasion, attackerLevel);
}
