// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Presence;

/// <summary>
/// Tiered threat/elite rank assigned to spawned monsters and bosses (ADR-048).
/// Higher ranks grant stronger stats, unlock special monster abilities, scaled status procs, and higher rewards.
/// </summary>
public enum MonsterRank : byte
{
    /// <summary>Standard creature (basic attacks only).</summary>
    Normal = 0,

    /// <summary>Hardened veteran (+stats, unlocks rank-1 skills).</summary>
    Veteran = 1,

    /// <summary>Elite foe (stronger stats, unlocks special AoE/spell skills, violet title badge).</summary>
    Elite = 2,

    /// <summary>Apex champion (high stats, +1 proc level, golden-amber title badge).</summary>
    Champion = 3,

    /// <summary>Mythic nightmare (extreme stats, +2 proc level, full skill kit, crimson/gold crown).</summary>
    Mythic = 4,

    /// <summary>Zone / Lair Boss (multi-phase AI &amp; signature abilities).</summary>
    Boss = 5,
}
