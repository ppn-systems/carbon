// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Functional room specialization derived from interior furniture and stations (ADR-046 D4).
/// </summary>
public enum RoomRole : byte
{
    /// <summary>No specialized role (unremarkable, outdoor, or empty enclosure).</summary>
    None = 0,

    /// <summary>Resting quarters containing intact beds for improved sleep recovery.</summary>
    Bedroom = 1,

    /// <summary>Production room containing workbenches or forges for crafting bonuses.</summary>
    Workshop = 2,

    /// <summary>Cooking room containing stoves or hearths for improved meal restoration.</summary>
    Kitchen = 3,

    /// <summary>Storage room containing multiple chests or shelves.</summary>
    Storeroom = 4,
}
