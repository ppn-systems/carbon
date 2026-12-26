// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// Server-authoritative tile-based construction lifecycle:
/// <c>PlaceBlueprint → DeliverMaterials → Frame → ApplyConstructionWork → Complete</c>, plus cancel (100% refund),
/// deconstruction (work + partial refund) and destruction by damage (smaller drop).
/// Every mutation validates ownership, reach, terrain and footprint rules and returns a <see cref="BuildMutationOutcome"/>.
/// State lives in <see cref="BuildingGrid"/> and <see cref="ConstructionLedger"/>, which a <see cref="ChunkWorld2D"/>
/// mirrors into chunk deltas for persistence and sync. Not thread-safe: call under the world lock / on the tick thread.
/// </summary>
public sealed class ConstructionEngine
{
    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly StructureCatalog _catalog;
    private readonly BuildAuthority _authority;
    private readonly StructureMaintenance _maintenance;
    private readonly PlacedPieces _pieces;

    /// <summary>Initializes a new instance of the <see cref="ConstructionEngine"/> class.</summary>
    /// <param name="grid">Grid of completed structures.</param>
    /// <param name="ledger">Store of construction sites and ownership records.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="environment">Terrain, prop and entity queries.</param>
    /// <param name="permissions">Ownership policy.</param>
    public ConstructionEngine(
        BuildingGrid grid,
        ConstructionLedger ledger,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        IBuildPermissions permissions)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(permissions);
        _authority = new BuildAuthority(_grid, _ledger, permissions);
        this.Rights = new StructureRights(_grid, _ledger, _catalog, environment, _authority);
        this.Placement = new PlacementRule(_grid, _ledger, _catalog, environment, _authority);
        TakeDownWork takeDown = new();
        _pieces = new PlacedPieces(_grid, _ledger, _catalog, takeDown);
        _maintenance = new StructureMaintenance(_grid, _catalog, _authority, this.Rights, _pieces, takeDown);
        this.Sites = new ConstructionSites(_ledger, _catalog, this.Rights, this.Placement, _pieces);
    }

    /// <summary>Gets the structure catalog.</summary>
    public StructureCatalog Catalog => _catalog;

    /// <summary>Gets the life of a construction site.</summary>
    public ConstructionSites Sites { get; }

    /// <summary>Gets whether a piece may be placed.</summary>
    public PlacementRule Placement { get; }

    /// <summary>Gets what covers a tile and who may change it.</summary>
    public StructureRights Rights { get; }

    /// <summary>Gets the construction site / ownership store.</summary>
    public ConstructionLedger Ledger => _ledger;

    /// <summary>
    /// Creates a service over a streamed world, persisting every change into its chunk deltas.
    /// </summary>
    /// <param name="world">The chunk world.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="permissions">Ownership policy.</param>
    /// <param name="isEntityAt">Optional predicate reporting live entities on a tile.</param>
    /// <returns>The service.</returns>
    public static ConstructionEngine ForWorld(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IBuildPermissions permissions,
        Func<int, int, bool>? isEntityAt = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        return new ConstructionEngine(world.Buildings, world.Construction, catalog, new ChunkConstructionEnvironment(world, isEntityAt), permissions);
    }

    /// <summary>
    /// Adds deconstruction work to a completed structure. Once the required work
    /// (<see cref="BuildingRules.DeconstructWorkFraction"/> of the build work) is reached the whole footprint is
    /// removed, wall autotiling and room/roof detection are refreshed, a covered floor is restored and
    /// <see cref="BuildingRules.DeconstructRefundFraction"/> of each material is refunded.
    /// </summary>
    /// <param name="actor">Server-resolved acting player.</param>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="workPoints">Work added this tick (positive).</param>
    /// <param name="refundSink">Receives the refunded materials.</param>
    /// <returns>The result; <see cref="ConstructionStage.Removed"/> once deconstructed.</returns>
    public BuildMutationOutcome ApplyDeconstructionWork(in BuildActor actor, int worldTileX, int worldTileY, float workPoints, IMaterialSink refundSink) =>
        _maintenance.ApplyDeconstructionWork(in actor, worldTileX, worldTileY, workPoints, refundSink);

    /// <summary>
    /// Repairs a damaged structure over time without dismantling it (ADR-046). Returns <see cref="BuildMutationOutcome.Progress"/>
    /// equal to the updated hit point fraction (1.0 when completely repaired).
    /// </summary>
    public BuildMutationOutcome ApplyRepairWork(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        float workPoints) =>
        _maintenance.ApplyRepairWork(in actor, worldTileX, worldTileY, workPoints);

    /// <summary>
    /// Uninstalls a <see cref="StructureDefinition.Minifiable"/> structure in place, restoring any covered floor,
    /// refunding 100% of its material cost to <paramref name="refundSink"/>, and outputting the uninstalled
    /// <see cref="StructureKind"/> so the server can ensure its kit item is returned (ADR-046).
    /// </summary>
    public BuildMutationOutcome TryUninstallStructure(
        in BuildActor actor,
        int worldTileX,
        int worldTileY,
        IMaterialSink? refundSink,
        out StructureKind uninstalledType) =>
        _maintenance.TryUninstallStructure(in actor, worldTileX, worldTileY, refundSink, out uninstalledType);

    /// <summary>
    /// Damages every tile of a completed structure (monster attacks, explosions, spikes). When it is destroyed the footprint
    /// is removed, a covered floor is restored and <see cref="BuildingRules.DestroyedDropFraction"/> of each material
    /// is dropped into <paramref name="dropSink"/>.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="damage">Damage amount (positive).</param>
    /// <param name="dropSink">Optional receiver of dropped materials (ground loot).</param>
    /// <returns>The result; <see cref="BuildMutationOutcome.Progress"/> is the remaining hit point fraction.</returns>
    public BuildMutationOutcome ApplyDamage(int worldTileX, int worldTileY, float damage, IMaterialSink? dropSink) =>
        _maintenance.ApplyDamage(worldTileX, worldTileY, damage, dropSink);

    /// <summary>
    /// Describes the completed structure covering a tile, so it can be built again after a base defence battle
    /// (ADR-096 D4). Furnace contents are left empty for the caller to fill.
    /// </summary>
    /// <param name="worldTileX">Any footprint tile X.</param>
    /// <param name="worldTileY">Any footprint tile Y.</param>
    /// <param name="anchorX">Anchor tile X.</param>
    /// <param name="anchorY">Anchor tile Y.</param>
    /// <param name="ruin">The description.</param>
    /// <returns><see langword="true"/> when a defined structure covers the tile.</returns>
    public bool TryCaptureRuin(int worldTileX, int worldTileY, out int anchorX, out int anchorY, out DefenceRuin? ruin)
    {
        ruin = null;
        anchorX = worldTileX;
        anchorY = worldTileY;
        if (!this.Rights.TryResolve(worldTileX, worldTileY, out ResolvedStructure resolved) || resolved.Definition is null)
        {
            return false;
        }

        anchorX = resolved.Footprint.AnchorX;
        anchorY = resolved.Footprint.AnchorY;
        CoveredFloor[] floors = new CoveredFloor[resolved.Footprint.Width * resolved.Footprint.Height];
        int at = 0;
        foreach ((int x, int y) in resolved.Footprint)
        {
            floors[at++] = _ledger.TryGetRecord(x, y, out StructureRecord below)
                ? new CoveredFloor(below.FloorBeneath, below.FloorOwnerId)
                : default;
        }

        ruin = new DefenceRuin(resolved.Definition.Type, resolved.Record.Rotation, resolved.Record.OwnerId, resolved.Footprint, floors, default);
        return true;
    }

    /// <summary>
    /// Builds a broken structure again at a share of its durability, with its owner, rotation and floor beneath. Refused
    /// while anything but a floor stands on its footprint.
    /// </summary>
    /// <param name="ruin">The broken structure.</param>
    /// <param name="durabilityFraction">Share of maximum durability, in (0, 1].</param>
    /// <returns><see langword="true"/> when it stands again.</returns>
    public bool TryRestoreRuin(DefenceRuin ruin, float durabilityFraction)
    {
        ArgumentNullException.ThrowIfNull(ruin);
        if (!_catalog.TryGet(ruin.Type, out StructureDefinition definition))
        {
            return false;
        }

        foreach ((int x, int y) in ruin.Footprint)
        {
            if (_grid.TryGetStructure(x, y, out StructureTile standing) &&
                standing.IsOccupied && standing.Category != StructureCategory.Floor)
            {
                return false;
            }
        }

        StructureTile tile = definition.CreateTile();
        tile = tile.ApplyDamage(tile.MaxDurability * (1f - durabilityFraction));
        int at = 0;
        foreach ((int x, int y) in ruin.Footprint)
        {
            CoveredFloor floor = ruin.Floors[at++];
            _pieces.Put(x, y, in tile, new StructureRecord(ruin.OwnerId, (byte)(x - ruin.Footprint.AnchorX), (byte)(y - ruin.Footprint.AnchorY), ruin.Rotation, floor.Type, floor.OwnerId));
        }

        return true;
    }
}
