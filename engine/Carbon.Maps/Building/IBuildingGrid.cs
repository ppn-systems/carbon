// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Mutable building grid interface for constructing, damaging, and interacting with structures.
/// </summary>
public interface IBuildingGrid : IReadOnlyBuildingGrid
{
    /// <summary>
    /// Attempts to construct a structure blueprint at the specified tile.
    /// Automatically updates connected wall shapes of adjacent neighbors.
    /// </summary>
    PlacementValidationResult TryPlaceStructure(
        int worldTileX,
        int worldTileY,
        StructureType structureType,
        BiomeType biome,
        bool hasNaturalSolidProp,
        out StructureTile placedStructure);

    /// <summary>
    /// Force-places a structure directly onto the grid without foundation validation (e.g. procedural generation / blueprints).
    /// </summary>
    void ForcePlaceStructure(int worldTileX, int worldTileY, StructureType structureType);

    /// <summary>
    /// Removes or demolishes the structure at the specified tile, updating neighbor connectivity.
    /// </summary>
    bool TryDemolishStructure(int worldTileX, int worldTileY);

    /// <summary>
    /// Inflicts durability damage upon the structure at the specified tile.
    /// If destroyed, collapses the structure and updates neighbor connectivity.
    /// </summary>
    bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, out StructureTile updatedStructure);

    /// <summary>
    /// Inflicts durability damage upon the structure at the specified tile if <paramref name="toolHarvestTier"/>
    /// meets or exceeds the structure's minimum harvest tier.
    /// </summary>
    bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, byte toolHarvestTier, out StructureTile updatedStructure);

    /// <summary>
    /// Toggles the operational state (Open / Closed) of a constructed door passage.
    /// </summary>
    bool ToggleDoor(int worldTileX, int worldTileY, out StructureTile updatedStructure);
}
