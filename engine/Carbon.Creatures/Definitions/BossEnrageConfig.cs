// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Definitions;

/// <summary>
/// How much a boss speeds up and hits harder once enraged (<c>monsters.json → enrage</c>). The threshold stays the shared
/// <c>BossEnrage.HealthFraction</c> because clients derive the enrage aura from replicated health without the catalog.
/// </summary>
public sealed class BossEnrageConfig
{
    /// <summary>Gets the move-speed multiplier while enraged.</summary>
    public float SpeedMultiplier { get; set; } = 1.15f;

    /// <summary>Gets the damage multiplier while enraged.</summary>
    public float DamageMultiplier { get; set; } = 1.18f;
}
