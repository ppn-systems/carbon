// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>
/// Resolved footprint anchor, dimensions, ownership record, and catalog definition of a placed structure.
/// </summary>
internal readonly record struct ResolvedStructure(
    Footprint Footprint,
    StructureRecord Record,
    StructureDefinition? Definition)
{
    /// <summary>Finds the completed structure covering a tile: its footprint, record and definition.</summary>
    public static bool TryFind(
        BuildingGrid grid,
        RecordBook records,
        StructureCatalog catalog,
        int worldTileX,
        int worldTileY,
        out ResolvedStructure resolved)
    {
        resolved = default;
        if (!grid.TryGetStructure(worldTileX, worldTileY, out StructureTile tile) || !tile.IsOccupied)
        {
            return false;
        }

        // Structures without a record (world-generated) are unowned single tiles.
        bool hasRecord = records.TryGetRecord(worldTileX, worldTileY, out StructureRecord record);
        StructureDefinition? definition = catalog.TryGet(tile.Type, out StructureDefinition found) ? found : null;
        (int width, int height) = definition is not null && hasRecord ? definition.GetFootprint(record.Rotation) : (1, 1);
        resolved = new ResolvedStructure(
            new Footprint(worldTileX - record.AnchorOffsetX, worldTileY - record.AnchorOffsetY, width, height), record, definition);
        return true;
    }

    public bool IsAnchor(int tileX, int tileY) => tileX == this.Footprint.AnchorX && tileY == this.Footprint.AnchorY;

    public BuildMutationOutcome Outcome(BuildOutcomeCode code, ConstructionStage stage, float progress) =>
        new(code, stage, this.Footprint, progress);
}
