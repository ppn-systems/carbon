// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Death;

/// <summary>
/// How a dead player chooses to respawn (ADR-031): free at the world spawn sanctuary or in-place for diamonds.
/// </summary>
public enum RespawnMode : byte
{
    /// <summary>Return to the world spawn point (sanctuary) for free with full vitals.</summary>
    Sanctuary = 0,

    /// <summary>Revive immediately at the death location by spending 1 Diamond.</summary>
    InPlaceWithDiamond = 1,
}
