// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>A chance for a monster type's landed hit to apply an effect (ADR-029 D7).</summary>
public sealed class MonsterStatusProc
{
    /// <summary>Gets the monster id from <c>monsters.json</c>.</summary>
    public string Monster { get; set; } = string.Empty;

    /// <summary>Gets the effect key.</summary>
    public string Effect { get; set; } = string.Empty;

    /// <summary>Gets the chance per landed hit, 0..1.</summary>
    public float Chance { get; set; }

    /// <summary>Gets the base level before monster level and night scaling (ADR-036 D7), 1..255.</summary>
    public byte Level { get; set; } = 1;

    /// <summary>Gets the duration override in seconds; 0 uses the effect's duration.</summary>
    public float DurationSeconds { get; set; }

    /// <summary>Gets the minimum mitigated damage, as a fraction of the victim's max HP, for the proc to roll (0 = any hit).</summary>
    public float MinDamageFraction { get; set; }
}
