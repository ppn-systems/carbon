// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>What covers a tile and who may change it. Not thread-safe: call under the world lock.</summary>
public sealed class StructureRights
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly BuildAuthority _authority;
    private readonly Confinement _confinement;
    private readonly RoofMarkRight _roofRight;

    internal StructureRights(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        BuildAuthority authority)
    {
        _grid = grid;
        _ledger = ledger;
        _catalog = catalog;
        _authority = authority;
        _confinement = new Confinement(grid, environment, this, authority);
        _roofRight = new RoofMarkRight(grid, ledger, authority);
    }

    /// <summary>
    /// Judges whether the actor may strike the completed structure on a tile: the right of <see cref="JudgeStructure"/>,
    /// or, for a walled-in player, the piece that holds them (<see cref="Confinement"/>).
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">The struck tile X.</param>
    /// <param name="worldTileY">The struck tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the refusal.</returns>
    public BuildOutcomeCode JudgeBlow(in BuildActor actor, int worldTileX, int worldTileY)
    {
        BuildOutcomeCode right = this.JudgeStructure(actor, worldTileX, worldTileY);
        return right == BuildOutcomeCode.PermissionDenied &&
            _confinement.IsHeldBy(actor, worldTileX, worldTileY)
                ? BuildOutcomeCode.Ok
                : right;
    }

    /// <summary>Judges whether the actor may change the completed structure on a tile (<see cref="BuildAuthority"/>).</summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> also when nothing stands there.</returns>
    public BuildOutcomeCode JudgeStructure(in BuildActor actor, int worldTileX, int worldTileY) =>
        this.TryResolve(worldTileX, worldTileY, out ResolvedStructure resolved)
            ? _authority.Judge(actor, resolved.Record.OwnerId, resolved.Footprint)
            : BuildOutcomeCode.Ok;

    /// <summary>Judges whether the actor may set or clear the no-roof mark on a tile (<see cref="RoofMarkRight"/>).</summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see cref="BuildOutcomeCode.Ok"/> or the refusal.</returns>
    public BuildOutcomeCode JudgeRoofMark(in BuildActor actor, int worldTileX, int worldTileY) =>
        _ledger.TryGetRecord(worldTileX, worldTileY, out _)
            ? this.JudgeStructure(actor, worldTileX, worldTileY)
            : _roofRight.Judge(actor, worldTileX, worldTileY);

    /// <summary>Gets whether the tile carries a structure owned by a world faction (a generated village).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> when players may not modify or build on the tile.</returns>
    public bool IsFactionProtected(int worldTileX, int worldTileY) =>
        _authority.IsFactionProtected(worldTileX, worldTileY);

    /// <summary>Finds the completed structure covering a tile: its footprint, record and definition.</summary>
    internal bool TryResolve(int worldTileX, int worldTileY, out ResolvedStructure resolved)
    {
        resolved = default;
        if (!_grid.TryGetStructure(worldTileX, worldTileY, out StructureTile tile) || !tile.IsOccupied)
        {
            return false;
        }

        // Structures without a record (world-generated) are unowned single tiles.
        bool hasRecord = _ledger.TryGetRecord(worldTileX, worldTileY, out StructureRecord record);
        StructureDefinition? definition = _catalog.TryGet(tile.Type, out StructureDefinition def) ? def : null;
        (int width, int height) = definition is not null && hasRecord ? definition.GetFootprint(record.Rotation) : (1, 1);
        resolved = new ResolvedStructure(new Footprint(worldTileX - record.AnchorOffsetX, worldTileY - record.AnchorOffsetY, width, height), record, definition);
        return true;
    }

    /// <summary>Finds the site covering a tile, when the actor may work on it and reaches it.</summary>
    internal bool TryResolveSite(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        int reach,
        out int anchorX,
        out int anchorY,
        out ConstructionSite site,
        out StructureDefinition definition,
        out BuildMutationOutcome failure)
    {
        definition = null!;
        if (!_ledger.TryGetSiteAt(worldTileX, worldTileY, out anchorX, out anchorY, out site))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.NotFound);
            return false;
        }

        if (!_catalog.TryGet(site.Type, out definition))
        {
            failure = BuildMutationOutcome.Fail(BuildOutcomeCode.UnknownStructure);
            return false;
        }

        BuildOutcomeCode right = _authority.Judge(actor, site.OwnerId, site.Footprint);
        if (right != BuildOutcomeCode.Ok)
        {
            failure = new BuildMutationOutcome(right, site.Stage, site.Footprint, 0f);
            return false;
        }

        if (site.Footprint.DistanceTo(actor.TileX, actor.TileY) > reach)
        {
            failure = new BuildMutationOutcome(BuildOutcomeCode.OutOfReach, site.Stage, site.Footprint, 0f);
            return false;
        }

        failure = default;
        return true;
    }
}
