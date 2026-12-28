// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Maps.Building;

/// <summary>
/// The construction of one world: puts its parts together and hands them out. State lives in <see cref="BuildingGrid"/>,
/// <see cref="SiteBook"/> and <see cref="RecordBook"/>, which a <see cref="ChunkWorld2D"/> mirrors into chunk deltas for persistence
/// and sync. Not thread-safe: call under the world lock / on the tick thread.
/// </summary>
public sealed class ConstructionEngine
{
    private readonly BuildingGrid _grid;
    private readonly SiteBook _sites;
    private readonly RecordBook _records;
    private readonly StructureCatalog _catalog;

    /// <summary>Initializes a new instance of the <see cref="ConstructionEngine"/> class.</summary>
    /// <param name="grid">Grid of completed structures.</param>
    /// <param name="sites">Construction sites.</param>
    /// <param name="records">Ownership records.</param>
    /// <param name="catalog">Structure definitions and rules.</param>
    /// <param name="environment">Terrain, prop and entity queries.</param>
    /// <param name="permissions">Ownership policy.</param>
    public ConstructionEngine(
        BuildingGrid grid,
        SiteBook sites,
        RecordBook records,
        StructureCatalog catalog,
        IConstructionEnvironment environment,
        IBuildPermissions permissions)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _sites = sites ?? throw new ArgumentNullException(nameof(sites));
        _records = records ?? throw new ArgumentNullException(nameof(records));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(permissions);
        BuildAuthority authority = new(_grid, _records, permissions);
        this.Authority = authority;
        this.Rights = new StructureRights(_grid, _sites, _records, _catalog, environment, authority);
        this.Placement = new PlacementRule(_grid, _sites, _records, _catalog, environment, authority);
        TakeDownWork takeDown = new();
        PlacedPieces pieces = new(_grid, _records, _catalog, takeDown, environment);
        this.Upkeep = new StructureMaintenance(_grid, _catalog, authority, this.Rights, pieces, takeDown);
        this.Raids = new RaidDamage(_grid, _records, _catalog, this.Rights, pieces);
        this.Sites = new ConstructionSites(_sites, _catalog, this.Rights, this.Placement, pieces);
    }

    /// <summary>Gets the structure catalog.</summary>
    public StructureCatalog Catalog => _catalog;

    /// <summary>Gets what players do to a completed piece.</summary>
    public StructureMaintenance Upkeep { get; }

    /// <summary>Gets what an attack does to completed pieces.</summary>
    public RaidDamage Raids { get; }

    /// <summary>Gets the life of a construction site.</summary>
    public ConstructionSites Sites { get; }

    /// <summary>Gets whether a piece may be placed.</summary>
    public PlacementRule Placement { get; }

    /// <summary>Gets the answer to who may change a piece.</summary>
    public BuildAuthority Authority { get; }

    /// <summary>Gets what covers a tile and who may change it.</summary>
    public StructureRights Rights { get; }

    /// <summary>Gets the construction sites as they are kept.</summary>
    public SiteBook SiteBook => _sites;

    /// <summary>Gets the ownership records.</summary>
    public RecordBook Records => _records;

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
        return new ConstructionEngine(world.Buildings, world.SiteBook, world.Records, catalog, new ChunkConstructionEnvironment(world, isEntityAt), permissions);
    }
}
