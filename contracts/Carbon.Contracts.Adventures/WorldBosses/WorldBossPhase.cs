// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.WorldBosses;

/// <summary>Where the scheduled world boss turn stands (ADR-102).</summary>
public enum WorldBossPhase : byte
{
    /// <summary>No turn to show.</summary>
    None = 0,

    /// <summary>The place is known; the boss has not appeared yet.</summary>
    Announced = 1,

    /// <summary>The boss is in the world.</summary>
    Active = 2,

    /// <summary>The boss was killed; rewards are paid.</summary>
    Defeated = 3,

    /// <summary>The time ran out; nothing is paid.</summary>
    Escaped = 4,
}
