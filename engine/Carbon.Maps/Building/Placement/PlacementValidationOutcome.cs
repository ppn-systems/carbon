// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Result status of a building placement evaluation.
/// </summary>
public enum PlacementValidationOutcome : byte
{
    /// <summary>
    /// Placement is valid and passes all foundation, terrain, and clearance criteria.
    /// </summary>
    Success = 0,

    /// <summary>
    /// Terrain load-bearing capacity is insufficient for the requested structure weight.
    /// </summary>
    InsufficientAffordance = 1,

    /// <summary>
    /// Placement is blocked by open water (ocean, river) without a bridge foundation.
    /// </summary>
    BlockedByWater = 2,

    /// <summary>
    /// Tile is currently obstructed by a solid natural prop (tree trunk, mineral rock) that must be cleared first.
    /// </summary>
    BlockedByNaturalObstacle = 3,

    /// <summary>
    /// Another constructed structure already occupies this tile.
    /// </summary>
    BlockedByExistingStructure = 4
}
