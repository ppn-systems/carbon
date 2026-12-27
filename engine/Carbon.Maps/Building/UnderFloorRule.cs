// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;

namespace Carbon.Maps.Building;

/// <summary>
/// Whether a floor may be laid under what stands on a tile (ADR-192 D2 to D4). Reading only; call under the world lock.
/// </summary>
internal sealed class UnderFloorRule(BuildingGrid grid, RecordBook records, StructureCatalog catalog, BuildAuthority authority)
{
    /// <summary>Gets whether this is a floor ordered where a piece stands that may have one under it.</summary>
    public static bool Covers(StructureDefinition incoming, in StructureTile standing) =>
        incoming.Category == StructureCategory.Floor &&
        standing.IsOccupied && !standing.IsDestroyed &&
        standing.Category is StructureCategory.Station or StructureCategory.Furniture or StructureCategory.Pillar or
            StructureCategory.Door;

    /// <summary>Judges a floor on a tile whose piece <see cref="Covers"/> it.</summary>
    /// <param name="floor">The floor ordered.</param>
    /// <param name="x">World tile X.</param>
    /// <param name="y">World tile Y.</param>
    /// <param name="actor">Who orders it; <c>null</c> for a preview, which asks no right.</param>
    /// <param name="replacesFloor">Whether another floor lies there already.</param>
    public BuildOutcomeCode Judge(StructureDefinition floor, int x, int y, BuildActor? actor, out bool replacesFloor)
    {
        replacesFloor = false;

        // D3: nothing under a bridge or what stands on one, under soil, or under what the world made for itself.
        if (floor.IsBridge ||
            !records.TryGetRecord(x, y, out StructureRecord record) ||
            !grid.TryGetStructure(x, y, out StructureTile standing) ||
            !catalog.TryGet(standing.Type, out StructureDefinition piece) ||
            !piece.Buildable ||
            FarmingRules.IsFarmStructure(piece.Type) ||
            grid.Bridges.IsBridge(record.FloorBeneath) ||
            record.FloorBeneath == floor.Type)
        {
            return BuildOutcomeCode.BlockedByExistingStructure;
        }

        replacesFloor = record.FloorBeneath != StructureKind.None;
        return actor is { } builder ? this.JudgeRight(builder, x, y) : BuildOutcomeCode.Ok;
    }

    /// <summary>
    /// Judges whether the actor may lay a floor under the piece on a tile (D4): the right to change the piece and, where a
    /// floor lies, that floor. Without it a stranger's floor would give them the floor owner's right over the piece.
    /// </summary>
    public BuildOutcomeCode JudgeRight(in BuildActor actor, int x, int y)
    {
        if (!ResolvedStructure.TryFind(grid, records, catalog, x, y, out ResolvedStructure piece))
        {
            return BuildOutcomeCode.Ok;
        }

        BuildOutcomeCode code = authority.Judge(actor, piece.Record.OwnerId, piece.Footprint);
        return code == BuildOutcomeCode.Ok && piece.Record.FloorBeneath != StructureKind.None
            ? authority.Judge(actor, piece.Record.FloorOwnerId, floorOwnerId: 0UL)
            : code;
    }
}
