// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Objective category for a daily bounty contract (ADR-077).
/// </summary>
public enum BountyObjectiveKind : byte
{
    /// <summary>Unset objective.</summary>
    None = 0,

    /// <summary>Defeat surface/overworld monsters of <c>TargetId</c>.</summary>
    KillOverworldMonster = 1,

    /// <summary>Defeat subterranean/cavern monsters of <c>TargetId</c>.</summary>
    KillCavernMonster = 2,

    // 3 was delivering material, which no contract ever asked for; it is not used again.

    /// <summary>Defeat a boss or elite monster of <c>TargetId</c>.</summary>
    KillBossOrElite = 4,
}
