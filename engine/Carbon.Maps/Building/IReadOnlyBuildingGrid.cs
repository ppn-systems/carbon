// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Read-only spatial grid interface for querying constructed structures, wall collision, and roof coverage.
/// Adheres to Interface Segregation Principle (ISP).
/// </summary>
public interface IReadOnlyBuildingGrid
{
    /// <summary>
    /// Attempts to retrieve the structure located at the specified world tile coordinates.
    /// </summary>
    bool TryGetStructure(int worldTileX, int worldTileY, out StructureTile structureTile);
}
