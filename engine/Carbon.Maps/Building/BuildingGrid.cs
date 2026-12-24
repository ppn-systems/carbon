// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Physics.Separation;
using Carbon.Physics.Shapes;
using Carbon.Maps.Building.Rooms;

namespace Carbon.Maps.Building;

/// <summary>
/// High-performance spatial building grid managing constructed structures, smart wall autotiling,
/// destructibility lifecycle, and physical obstacle collision. Zero heap allocations during gameplay queries.
/// </summary>
public sealed class BuildingGrid : IReadOnlyBuildingGrid
{
    private const int StructureCellShift = 4;
    private readonly ConcurrentDictionary<(int X, int Y), StructureTile> _structures = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _structureCells = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _roofSupportCells = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _campfires = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _campfireCells = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _spikeTraps = new();

    // Light-giving structures by cell. A cell's array is replaced, never changed, so a query allocates nothing.
    private readonly ConcurrentDictionary<(int X, int Y), LightSource[]> _lightCells = new();
    private readonly StructureCatalog _catalog;
    private readonly int _maxLightRadius;
    private readonly ConcurrentDictionary<(int X, int Y), bool> _roofCache = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _noRoofTiles = new();
    private static readonly Lazy<StructureCatalog> s_embeddedCatalog = new(StructureCatalog.LoadEmbedded);
    private readonly Func<int, int, bool> _isConnectableDelegate;
    private readonly Func<int, int, bool> _supportsRoofDelegate;
    private readonly Func<int, int, bool> _isRoomBoundaryDelegate;
    private readonly Action<int, int, StructureTile>? _onStructureChanged;
    private readonly Action<int, int, WallConnectivityMask>? _onConnectivityUpdated;
    private readonly Action<int, int, bool>? _onNoRoofChanged;
    private readonly ConcurrentDictionary<(int X, int Y), int> _cellLayoutRevisions = new();
    private int _revision;
    private int _layoutRevision;
    private int _structureCount;
    private int _trapCount;

    /// <summary>
    /// Initializes a new standalone instance of the <see cref="BuildingGrid"/> class.
    /// </summary>
    public BuildingGrid()
        : this(catalog: null)
    {
    }

    /// <summary>Initializes a standalone grid whose structures are those of <paramref name="catalog"/>.</summary>
    /// <param name="catalog">The structures of the host; <see langword="null"/> for the shipped ones.</param>
    public BuildingGrid(StructureCatalog? catalog)
    {
        _catalog = catalog ?? s_embeddedCatalog.Value;
        _maxLightRadius = MaxLightRadius(_catalog);
        _isConnectableDelegate = this.IsConnectableAt;
        _supportsRoofDelegate = this.SupportsRoofAt;
        _isRoomBoundaryDelegate = this.IsRoomBoundaryAt;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuildingGrid"/> class wired to delta synchronization callbacks.
    /// </summary>
    internal BuildingGrid(
        Action<int, int, StructureTile>? onStructureChanged,
        Action<int, int, WallConnectivityMask>? onConnectivityUpdated = null,
        Action<int, int, bool>? onNoRoofChanged = null,
        StructureCatalog? catalog = null)
        : this(catalog)
    {
        _onStructureChanged = onStructureChanged;
        _onConnectivityUpdated = onConnectivityUpdated;
        _onNoRoofChanged = onNoRoofChanged;
    }

    /// <inheritdoc/>
    public int StructureCount => Volatile.Read(ref _structureCount);

    /// <summary>Gets whether at least one intact spike trap is currently placed in the grid.</summary>
    public bool HasActiveTraps => Volatile.Read(ref _trapCount) > 0;

    /// <summary>
    /// Gets a counter bumped by every change to the set or shape of structures (placement, removal, destruction, door
    /// toggles, chunk imports). Lets readers such as the roof renderer cache room detection.
    /// </summary>
    public int Revision => Volatile.Read(ref _revision);

    /// <summary>Tile-to-cell shift of <see cref="LayoutStampOfCells"/>.</summary>
    internal const int LayoutCellShift = StructureCellShift;

    /// <summary>Gets a counter bumped when a structure is placed, removed or destroyed (not by door or damage changes).</summary>
    internal int LayoutRevision => Volatile.Read(ref _layoutRevision);

    /// <summary>Sums the layout revisions of a cell rectangle; it grows exactly when a structure in it changes.</summary>
    internal long LayoutStampOfCells(int minCellX, int minCellY, int maxCellX, int maxCellY)
    {
        long stamp = 0;
        for (int y = minCellY; y <= maxCellY; y++)
        {
            for (int x = minCellX; x <= maxCellX; x++)
            {
                stamp += _cellLayoutRevisions.GetValueOrDefault((x, y));
            }
        }

        return stamp;
    }

    private void TouchLayout(int worldTileX, int worldTileY) =>
        this.TouchLayoutCell((worldTileX >> StructureCellShift, worldTileY >> StructureCellShift));

    private void TouchLayoutCell((int X, int Y) cell)
    {
        _ = _cellLayoutRevisions.AddOrUpdate(cell, 1, static (_, revision) => revision + 1);
        _ = Interlocked.Increment(ref _layoutRevision);
    }

    /// <summary>
    /// Gets a snapshot enumerable of all placed structures and their coordinates.
    /// </summary>
    public IEnumerable<KeyValuePair<(int X, int Y), StructureTile>> PlacedStructures => _structures;

    /// <inheritdoc/>
    public bool TryGetStructure(int worldTileX, int worldTileY, out StructureTile structureTile)
    {
        if (Volatile.Read(ref _structureCount) == 0)
        {
            structureTile = StructureTile.Empty;
            return false;
        }

        return _structures.TryGetValue((worldTileX, worldTileY), out structureTile);
    }

    /// <inheritdoc/>
    public bool IsSolidAt(int worldTileX, int worldTileY) =>
        Volatile.Read(ref _structureCount) > 0 &&
        _structures.TryGetValue((worldTileX, worldTileY), out StructureTile structure) &&
        structure.IsSolid;

    /// <summary>Gets whether the tile is marked as an explicit open-sky no-roof zone (ADR-046).</summary>
    public bool IsNoRoofAt(int worldTileX, int worldTileY) => _noRoofTiles.ContainsKey((worldTileX, worldTileY));

    /// <summary>Marks or clears an explicit open-sky no-roof zone on the given world tile (ADR-046).</summary>
    public bool SetNoRoof(int worldTileX, int worldTileY, bool noRoof)
    {
        bool changed = noRoof
            ? _noRoofTiles.TryAdd((worldTileX, worldTileY), 1)
            : _noRoofTiles.TryRemove((worldTileX, worldTileY), out _);
        if (!changed)
        {
            return false;
        }

        _roofCache.Clear();
        _ = Interlocked.Increment(ref _revision);
        _onNoRoofChanged?.Invoke(worldTileX, worldTileY, noRoof);
        return true;
    }

    /// <summary>
    /// Gets whether any structure has been placed inside the 16x16 building cell (<paramref name="cellX"/>, <paramref name="cellY"/>).
    /// </summary>
    /// <param name="cellX">Cell X coordinate (<c>worldTileX &gt;&gt; 4</c>).</param>
    /// <param name="cellY">Cell Y coordinate (<c>worldTileY &gt;&gt; 4</c>).</param>
    /// <returns><see langword="true"/> when at least one structure has been recorded in the cell.</returns>
    public bool HasStructuresInCell(int cellX, int cellY) => _structureCells.ContainsKey((cellX, cellY));

    /// <inheritdoc/>
    public bool IsRoofedAt(int worldTileX, int worldTileY)
    {
        if (Volatile.Read(ref _structureCount) == 0 ||
            this.IsNoRoofAt(worldTileX, worldTileY) ||
            !this.HasStructureNearRoofSpan(worldTileX, worldTileY))
        {
            return false;
        }

        if (_roofCache.TryGetValue((worldTileX, worldTileY), out bool cached))
        {
            return cached;
        }

        bool roofed = this.ComputeIsRoofedAt(worldTileX, worldTileY);
        if (_roofCache.Count >= 16_384)
        {
            _roofCache.Clear();
        }

        _roofCache[(worldTileX, worldTileY)] = roofed;
        return roofed;
    }

    private bool HasStructureNearRoofSpan(int worldTileX, int worldTileY)
    {
        if (_roofSupportCells.IsEmpty)
        {
            return false;
        }

        int minBx = (worldTileX - RoomDetector.DefaultMaxRoofSpan) >> StructureCellShift;
        int maxBx = (worldTileX + RoomDetector.DefaultMaxRoofSpan) >> StructureCellShift;
        int minBy = (worldTileY - RoomDetector.DefaultMaxRoofSpan) >> StructureCellShift;
        int maxBy = (worldTileY + RoomDetector.DefaultMaxRoofSpan) >> StructureCellShift;
        for (int by = minBy; by <= maxBy; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (_roofSupportCells.ContainsKey((bx, by)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool IsNearCampfire(int worldTileX, int worldTileY, int radiusTiles)
    {
        if (radiusTiles < 0 || _campfires.IsEmpty)
        {
            return false;
        }

        int minBx = (worldTileX - radiusTiles) >> StructureCellShift;
        int maxBx = (worldTileX + radiusTiles) >> StructureCellShift;
        int minBy = (worldTileY - radiusTiles) >> StructureCellShift;
        int maxBy = (worldTileY + radiusTiles) >> StructureCellShift;
        bool anyCell = false;
        for (int by = minBy; by <= maxBy && !anyCell; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (_campfireCells.ContainsKey((bx, by)))
                {
                    anyCell = true;
                    break;
                }
            }
        }

        if (!anyCell)
        {
            return false;
        }

        long rSq = (long)radiusTiles * radiusTiles;
        for (int dy = -radiusTiles; dy <= radiusTiles; dy++)
        {
            long dySq = (long)dy * dy;
            for (int dx = -radiusTiles; dx <= radiusTiles; dx++)
            {
                if (((long)dx * dx) + dySq <= rSq && _campfires.ContainsKey((worldTileX + dx, worldTileY + dy)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool IsInLight(int worldTileX, int worldTileY)
    {
        if (_lightCells.IsEmpty)
        {
            return false;
        }

        int reach = _maxLightRadius;
        int minBx = (worldTileX - reach) >> StructureCellShift;
        int maxBx = (worldTileX + reach) >> StructureCellShift;
        int minBy = (worldTileY - reach) >> StructureCellShift;
        int maxBy = (worldTileY + reach) >> StructureCellShift;
        for (int by = minBy; by <= maxBy; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (!_lightCells.TryGetValue((bx, by), out LightSource[]? lights))
                {
                    continue;
                }

                for (int i = 0; i < lights.Length; i++)
                {
                    long dx = lights[i].X - worldTileX;
                    long dy = lights[i].Y - worldTileY;
                    if ((dx * dx) + (dy * dy) <= (long)lights[i].Radius * lights[i].Radius)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static int MaxLightRadius(StructureCatalog catalog)
    {
        int max = 0;
        foreach (StructureDefinition definition in catalog.Definitions)
        {
            max = Math.Max(max, definition.LightRadiusTiles);
        }

        return max;
    }

    // A furnace gives light only while it burns (its lit state is the open door state, see SetFurnaceLit).
    private int LightRadiusOf(in StructureTile tile) =>
        !tile.IsDestroyed &&
        (tile.Type != StructureKind.Furnace || tile.DoorState == DoorState.Open) &&
        _catalog.TryGet(tile.Type, out StructureDefinition definition)
            ? definition.LightRadiusTiles
            : 0;

    private void SetLight(int worldTileX, int worldTileY, int radius)
    {
        (int X, int Y) cell = (worldTileX >> StructureCellShift, worldTileY >> StructureCellShift);
        _ = _lightCells.TryGetValue(cell, out LightSource[]? lights);
        int at = -1;
        for (int i = 0; lights is not null && i < lights.Length; i++)
        {
            if (lights[i].X == worldTileX && lights[i].Y == worldTileY)
            {
                at = i;
                break;
            }
        }

        if (radius <= 0)
        {
            if (at < 0)
            {
                return;
            }

            if (lights!.Length == 1)
            {
                _ = _lightCells.TryRemove(cell, out _);
                return;
            }

            LightSource[] fewer = new LightSource[lights.Length - 1];
            Array.Copy(lights, fewer, at);
            Array.Copy(lights, at + 1, fewer, at, fewer.Length - at);
            _lightCells[cell] = fewer;
            return;
        }

        LightSource light = new(worldTileX, worldTileY, radius);
        if (at >= 0 && lights![at] == light)
        {
            return;
        }

        LightSource[] next = new LightSource[at >= 0 ? lights!.Length : (lights?.Length ?? 0) + 1];
        lights?.CopyTo(next, 0);
        next[at >= 0 ? at : next.Length - 1] = light;
        _lightCells[cell] = next;
    }

    private void TrackSpecialStructures(int worldTileX, int worldTileY, in StructureTile tile)
    {
        this.SetLight(worldTileX, worldTileY, this.LightRadiusOf(in tile));

        if (tile.Type == StructureKind.Campfire && !tile.IsDestroyed)
        {
            _campfires[(worldTileX, worldTileY)] = 1;
            _campfireCells[(worldTileX >> StructureCellShift, worldTileY >> StructureCellShift)] = 1;
        }
        else
        {
            _ = _campfires.TryRemove((worldTileX, worldTileY), out _);
        }

        if (tile.Type == StructureKind.SpikeTrap && tile.IsOccupied && !tile.IsDestroyed)
        {
            if (_spikeTraps.TryAdd((worldTileX, worldTileY), 1))
            {
                _ = Interlocked.Increment(ref _trapCount);
            }
        }
        else if (_spikeTraps.TryRemove((worldTileX, worldTileY), out _))
        {
            _ = Interlocked.Decrement(ref _trapCount);
        }
    }

    private void UntrackSpecialStructures(int worldTileX, int worldTileY)
    {
        this.SetLight(worldTileX, worldTileY, 0);
        _ = _campfires.TryRemove((worldTileX, worldTileY), out _);
        if (_spikeTraps.TryRemove((worldTileX, worldTileY), out _))
        {
            _ = Interlocked.Decrement(ref _trapCount);
        }
    }

    /// <summary>
    /// Appends the tiles of every enclosed room on or beside the tile: those whose roof a wall or door there can open or
    /// close, however far they reach.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="tiles">Receives the tiles.</param>
    public void CollectRoomsBeside(int worldTileX, int worldTileY, List<(int X, int Y)> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (!tiles.Contains((worldTileX + dx, worldTileY + dy)))
                {
                    RoomDetector.CollectRoom(worldTileX + dx, worldTileY + dy, _isRoomBoundaryDelegate, tiles);
                }
            }
        }
    }

    /// <summary>
    /// Evaluates whether a structure at (worldTileX, worldTileY) forms a room perimeter boundary (intact wall or door).
    /// </summary>
    public bool IsRoomBoundaryAt(int worldTileX, int worldTileY) =>
        _structures.TryGetValue((worldTileX, worldTileY), out StructureTile structure) &&
        !structure.IsDestroyed &&
        (structure.Category is StructureCategory.Wall or StructureCategory.Door);

    private bool ComputeIsRoofedAt(int worldTileX, int worldTileY)
    {
        if (_structures.TryGetValue((worldTileX, worldTileY), out StructureTile structure) && !structure.IsDestroyed)
        {
            if (structure.HasRoof)
            {
                return true;
            }

            if (structure.Category is StructureCategory.Wall or StructureCategory.Door)
            {
                return this.IsAdjacentInteriorRoofed(worldTileX, worldTileY);
            }
        }

        return this.ComputeInteriorTileRoofed(worldTileX, worldTileY);
    }

    private bool IsAdjacentInteriorRoofed(int boundaryX, int boundaryY)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int nx = boundaryX + dx;
                int ny = boundaryY + dy;
                if (!this.IsRoomBoundaryAt(nx, ny) && this.ComputeInteriorTileRoofed(nx, ny))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool ComputeInteriorTileRoofed(int worldTileX, int worldTileY) =>
        RoomDetector.IsTileRoofed(worldTileX, worldTileY, _supportsRoofDelegate) &&
        RoomDetector.IsTileEnclosed(worldTileX, worldTileY, _isRoomBoundaryDelegate);

    /// <summary>
    /// Evaluates whether a structure at (worldTileX, worldTileY) is actively capable of supporting a roof.
    /// </summary>
    public bool SupportsRoofAt(int worldTileX, int worldTileY) =>
        _structures.TryGetValue((worldTileX, worldTileY), out StructureTile structure) && structure.SupportsRoof;

    /// <inheritdoc/>
    public PlacementValidationOutcome TryPlaceStructure(
        int worldTileX,
        int worldTileY,
        StructureKind structureType,
        BiomeKind biome,
        bool hasNaturalSolidProp,
        out StructureTile placedStructure)
    {
        TerrainAffordance affordance = BuildingFoundation.GetAffordance(biome);
        bool hasExistingStructure = _structures.ContainsKey((worldTileX, worldTileY));

        bool known = _catalog.TryGet(structureType, out StructureDefinition definition);
        PlacementValidationOutcome result = known
            ? BuildingFoundation.ValidatePlacement(affordance, definition.Affordance, hasNaturalSolidProp, hasExistingStructure)
            : BuildingFoundation.ValidatePlacement(affordance, structureType, hasNaturalSolidProp, hasExistingStructure);
        if (result != PlacementValidationOutcome.Success)
        {
            placedStructure = StructureTile.Empty;
            return result;
        }

        // A kind the catalog does not know has no tile to place.
        StructureTile blueprint = known ? definition.CreateTile() : StructureTile.Empty;
        if (!blueprint.IsOccupied)
        {
            placedStructure = StructureTile.Empty;
            return PlacementValidationOutcome.InsufficientAffordance;
        }

        if (WallAutotiler.CanConnectToWall(blueprint.Category))
        {
            WallConnectivityMask mask = WallAutotiler.ComputeConnectivity(worldTileX, worldTileY, _isConnectableDelegate);
            blueprint = blueprint.WithConnectivity(mask);
        }

        if (_structures.TryAdd((worldTileX, worldTileY), blueprint))
        {
            _ = Interlocked.Increment(ref _structureCount);
        }
        else
        {
            _structures[(worldTileX, worldTileY)] = blueprint;
        }
        (int X, int Y) cell = (worldTileX >> StructureCellShift, worldTileY >> StructureCellShift);
        _structureCells[cell] = 1;
        if (blueprint.SupportsRoof || blueprint.HasRoof)
        {
            _roofSupportCells[cell] = 1;
        }

        this.TrackSpecialStructures(worldTileX, worldTileY, in blueprint);
        placedStructure = blueprint;
        _roofCache.Clear();
        this.TouchLayout(worldTileX, worldTileY);
        _ = Interlocked.Increment(ref _revision);

        // Automatically update the 4 cardinal neighbors so they snap to the new structure
        this.UpdateNeighborConnectivity(worldTileX, worldTileY);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, blueprint);

        return PlacementValidationOutcome.Success;
    }

    /// <inheritdoc/>
    public void ForcePlaceStructure(int worldTileX, int worldTileY, StructureKind structureType)
    {
        if (!_catalog.TryGet(structureType, out StructureDefinition definition))
        {
            return;
        }

        StructureTile blueprint = definition.CreateTile();

        if (WallAutotiler.CanConnectToWall(blueprint.Category))
        {
            WallConnectivityMask mask = WallAutotiler.ComputeConnectivity(worldTileX, worldTileY, _isConnectableDelegate);
            blueprint = blueprint.WithConnectivity(mask);
        }

        if (_structures.TryAdd((worldTileX, worldTileY), blueprint))
        {
            _ = Interlocked.Increment(ref _structureCount);
        }
        else
        {
            _structures[(worldTileX, worldTileY)] = blueprint;
        }
        (int X, int Y) cell = (worldTileX >> StructureCellShift, worldTileY >> StructureCellShift);
        _structureCells[cell] = 1;
        if (blueprint.SupportsRoof || blueprint.HasRoof)
        {
            _roofSupportCells[cell] = 1;
        }

        this.TrackSpecialStructures(worldTileX, worldTileY, in blueprint);
        _roofCache.Clear();
        this.TouchLayout(worldTileX, worldTileY);
        _ = Interlocked.Increment(ref _revision);
        this.UpdateNeighborConnectivity(worldTileX, worldTileY);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, blueprint);
    }

    /// <summary>
    /// Places a fully specified structure tile (e.g. a completed construction built from a data-driven definition)
    /// without foundation validation, recomputing wall autotiling for the tile and its neighbors.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="structure">The structure to place; an empty tile is ignored.</param>
    public void PlaceStructure(int worldTileX, int worldTileY, in StructureTile structure)
    {
        if (!structure.IsOccupied)
        {
            return;
        }

        StructureTile placed = structure;
        if (WallAutotiler.CanConnectToWall(placed.Category))
        {
            placed = placed.WithConnectivity(WallAutotiler.ComputeConnectivity(worldTileX, worldTileY, _isConnectableDelegate));
        }

        if (_structures.TryAdd((worldTileX, worldTileY), placed))
        {
            _ = Interlocked.Increment(ref _structureCount);
        }
        else
        {
            _structures[(worldTileX, worldTileY)] = placed;
        }
        (int X, int Y) cell = (worldTileX >> StructureCellShift, worldTileY >> StructureCellShift);
        _structureCells[cell] = 1;
        if (placed.SupportsRoof || placed.HasRoof)
        {
            _roofSupportCells[cell] = 1;
        }

        this.TrackSpecialStructures(worldTileX, worldTileY, in placed);
        _roofCache.Clear();
        this.TouchLayout(worldTileX, worldTileY);
        _ = Interlocked.Increment(ref _revision);
        this.UpdateNeighborConnectivity(worldTileX, worldTileY);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, placed);
    }

    /// <inheritdoc/>
    public bool TryDemolishStructure(int worldTileX, int worldTileY)
    {
        if (_structures.TryRemove((worldTileX, worldTileY), out _))
        {
            _ = Interlocked.Decrement(ref _structureCount);
            this.UntrackSpecialStructures(worldTileX, worldTileY);
            this.TouchLayout(worldTileX, worldTileY);
            _roofCache.Clear();
            _ = Interlocked.Increment(ref _revision);
            this.UpdateNeighborConnectivity(worldTileX, worldTileY);
            _onStructureChanged?.Invoke(worldTileX, worldTileY, StructureTile.Empty);
            return true;
        }

        return false;
    }

    /// <inheritdoc/>
    public bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, out StructureTile updatedStructure) =>
        this.ApplyDamage(worldTileX, worldTileY, damageAmount, byte.MaxValue, out updatedStructure);

    /// <inheritdoc/>
    public bool ApplyDamage(int worldTileX, int worldTileY, float damageAmount, byte toolHarvestTier, out StructureTile updatedStructure)
    {
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        if (toolHarvestTier < current.Destructibility.HarvestTier)
        {
            updatedStructure = current;
            return false;
        }

        updatedStructure = current.ApplyDamage(damageAmount);
        _structures[(worldTileX, worldTileY)] = updatedStructure;

        if (updatedStructure.IsDestroyed)
        {
            this.TrackSpecialStructures(worldTileX, worldTileY, in updatedStructure);
            // Structure collapsed; invalidate roof enclosures and disconnect adjacent walls
            this.TouchLayout(worldTileX, worldTileY);
            _roofCache.Clear();
            _ = Interlocked.Increment(ref _revision);
            this.UpdateNeighborConnectivity(worldTileX, worldTileY);
        }

        _onStructureChanged?.Invoke(worldTileX, worldTileY, updatedStructure);
        return true;
    }

    /// <summary>
    /// Restores up to <paramref name="healAmount"/> durability points on a non-destroyed structure tile.
    /// </summary>
    public bool RepairStructure(int worldTileX, int worldTileY, float healAmount, out StructureTile updatedStructure)
    {
        if (healAmount <= 0f || !_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current))
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        if (current.IsDestroyed || current.CurrentDurability >= current.MaxDurability)
        {
            updatedStructure = current;
            return false;
        }

        float restored = MathF.Min(current.MaxDurability, current.CurrentDurability + healAmount);
        updatedStructure = current with
        {
            Destructibility = current.Destructibility with { CurrentDurability = restored }
        };
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        _onStructureChanged?.Invoke(worldTileX, worldTileY, updatedStructure);
        return true;
    }

    /// <inheritdoc/>
    public bool ToggleDoor(int worldTileX, int worldTileY, out StructureTile updatedStructure)
    {
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current) || current.Category != StructureCategory.Door)
        {
            updatedStructure = StructureTile.Empty;
            return false;
        }

        DoorState nextState = current.DoorState == DoorState.Closed ? DoorState.Open : DoorState.Closed;
        updatedStructure = current.WithDoorState(nextState);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        _ = Interlocked.Increment(ref _revision);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, updatedStructure);
        return true;
    }

    /// <summary>
    /// Explicitly sets a door's operational state (used by server auto-door open/close without toggling HoldOpen).
    /// </summary>
    public bool SetDoorState(int worldTileX, int worldTileY, DoorState nextState, out StructureTile updatedStructure)
    {
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current) ||
            current.Category != StructureCategory.Door ||
            current.IsDestroyed ||
            current.DoorState == nextState)
        {
            updatedStructure = current;
            return false;
        }

        updatedStructure = current.WithDoorState(nextState);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        _ = Interlocked.Increment(ref _revision);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, updatedStructure);
        return true;
    }

    /// <summary>
    /// Lights or puts out a furnace (ADR-053): its lit state travels in <see cref="StructureTile.DoorState"/>
    /// (<see cref="DoorState.Open"/> = lit), so the existing structure replication and open-shape art carry it.
    /// </summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="lit">Whether the furnace burns.</param>
    /// <param name="updatedStructure">The furnace after the change.</param>
    /// <returns><see langword="true"/> when the tile holds an intact furnace whose lit state changed.</returns>
    public bool SetFurnaceLit(int worldTileX, int worldTileY, bool lit, out StructureTile updatedStructure)
    {
        DoorState nextState = lit ? DoorState.Open : DoorState.Closed;
        if (!_structures.TryGetValue((worldTileX, worldTileY), out StructureTile current) ||
            current.Type != StructureKind.Furnace ||
            current.IsDestroyed ||
            current.DoorState == nextState)
        {
            updatedStructure = current;
            return false;
        }

        updatedStructure = current.WithDoorState(nextState);
        _structures[(worldTileX, worldTileY)] = updatedStructure;
        this.SetLight(worldTileX, worldTileY, this.LightRadiusOf(in updatedStructure));
        _ = Interlocked.Increment(ref _revision);
        _onStructureChanged?.Invoke(worldTileX, worldTileY, updatedStructure);
        return true;
    }

    /// <inheritdoc/>
    public bool ResolveCollision(ref Vector2 position, float radius, float tileSize, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        if (Volatile.Read(ref _structureCount) == 0)
        {
            return false;
        }

        bool collided = false;

        int minTx = (int)MathF.Floor((position.X - radius) / tileSize);
        int maxTx = (int)MathF.Floor((position.X + radius) / tileSize);
        int minTy = (int)MathF.Floor((position.Y - radius) / tileSize);
        int maxTy = (int)MathF.Floor((position.Y + radius) / tileSize);

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!this.IsSolidAt(tx, ty))
                {
                    continue;
                }

                // Tile bounding box
                float boxMinX = tx * tileSize;
                float boxMinY = ty * tileSize;
                float boxMaxX = boxMinX + tileSize;
                float boxMaxY = boxMinY + tileSize;

                // Find closest point on AABB to circle center
                float closestX = Math.Clamp(position.X, boxMinX, boxMaxX);
                float closestY = Math.Clamp(position.Y, boxMinY, boxMaxY);

                Vector2 diff = position - new Vector2(closestX, closestY);
                float distSq = diff.LengthSquared();

                if (distSq < radius * radius)
                {
                    collided = true;
                    if (distSq > 0.0001f)
                    {
                        float dist = MathF.Sqrt(distSq);
                        Vector2 normal = diff / dist;
                        float penetration = radius - dist;
                        position += normal * penetration;
                        pushNormal += normal;
                    }
                    else
                    {
                        // Circle center is inside tile; push out via the nearest face so doors never shove entities inward.
                        float distLeft = position.X - boxMinX;
                        float distRight = boxMaxX - position.X;
                        float distTop = position.Y - boxMinY;
                        float distBottom = boxMaxY - position.Y;
                        float minDist = MathF.Min(MathF.Min(distLeft, distRight), MathF.Min(distTop, distBottom));
                        Vector2 normal;
                        if (minDist == distLeft)
                        {
                            normal = new Vector2(-1f, 0f);
                            position.X = boxMinX - radius;
                        }
                        else if (minDist == distRight)
                        {
                            normal = new Vector2(1f, 0f);
                            position.X = boxMaxX + radius;
                        }
                        else if (minDist == distTop)
                        {
                            normal = new Vector2(0f, -1f);
                            position.Y = boxMinY - radius;
                        }
                        else
                        {
                            normal = new Vector2(0f, 1f);
                            position.Y = boxMaxY + radius;
                        }

                        pushNormal += normal;
                    }
                }
            }
        }

        if (collided && pushNormal.LengthSquared() > 0.0001f)
        {
            pushNormal = Vector2.Normalize(pushNormal);
        }

        return collided;
    }

    /// <inheritdoc/>
    public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, float tileSize, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        if (Volatile.Read(ref _structureCount) == 0)
        {
            return false;
        }

        bool collided = false;

        Aabb2D worldBox = localBox.Offset(position);
        int minTx = (int)MathF.Floor(worldBox.Min.X / tileSize);
        int maxTx = (int)MathF.Floor(worldBox.Max.X / tileSize);
        int minTy = (int)MathF.Floor(worldBox.Min.Y / tileSize);
        int maxTy = (int)MathF.Floor(worldBox.Max.Y / tileSize);

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                if (!this.IsSolidAt(tx, ty))
                {
                    continue;
                }

                float boxMinX = tx * tileSize;
                float boxMinY = ty * tileSize;
                Aabb2D tileBox = new(new Vector2(boxMinX, boxMinY), new Vector2(boxMinX + tileSize, boxMinY + tileSize));
                if (EntitySeparation.ResolveStaticAabb(ref position, in localBox, in tileBox, ref pushNormal))
                {
                    collided = true;
                }
            }
        }

        if (collided && pushNormal.LengthSquared() > 0.0001f)
        {
            pushNormal = Vector2.Normalize(pushNormal);
        }

        return collided;
    }

    /// <summary>
    /// Replaces all constructed structures inside the specified chunk with the imported chunk delta state
    /// and stitches wall connectivity along the chunk boundary without firing mutation callbacks.
    /// </summary>
    internal void ApplyChunkStructures(int chunkX, int chunkY, IReadOnlyDictionary<int, StructureTile> structures)
    {
        if (structures.Count == 0)
        {
            int cellBaseX = chunkX * 2;
            int cellBaseY = chunkY * 2;
            if (!_structureCells.ContainsKey((cellBaseX, cellBaseY)) &&
                !_structureCells.ContainsKey((cellBaseX + 1, cellBaseY)) &&
                !_structureCells.ContainsKey((cellBaseX, cellBaseY + 1)) &&
                !_structureCells.ContainsKey((cellBaseX + 1, cellBaseY + 1)))
            {
                return;
            }
        }

        for (int cellY = 0; cellY < 2; cellY++)
        {
            for (int cellX = 0; cellX < 2; cellX++)
            {
                this.TouchLayoutCell(((chunkX * 2) + cellX, (chunkY * 2) + cellY));
            }
        }

        _roofCache.Clear();
        _ = Interlocked.Increment(ref _revision);
        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            int wy = baseY + ly;
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int wx = baseX + lx;
                int localIndex = (ly * Chunk2D.Size) + lx;
                if (structures.TryGetValue(localIndex, out StructureTile incoming) && incoming.IsOccupied)
                {
                    if (_structures.TryAdd((wx, wy), incoming))
                    {
                        _ = Interlocked.Increment(ref _structureCount);
                    }
                    else
                    {
                        _structures[(wx, wy)] = incoming;
                    }

                    (int X, int Y) cell = (wx >> StructureCellShift, wy >> StructureCellShift);
                    _structureCells[cell] = 1;
                    if (incoming.SupportsRoof || incoming.HasRoof)
                    {
                        _roofSupportCells[cell] = 1;
                    }

                    this.TrackSpecialStructures(wx, wy, in incoming);
                }
                else
                {
                    if (_structures.TryRemove((wx, wy), out _))
                    {
                        _ = Interlocked.Decrement(ref _structureCount);
                    }
                    this.UntrackSpecialStructures(wx, wy);
                }
            }
        }

        for (int ly = -1; ly <= Chunk2D.Size; ly++)
        {
            int wy = baseY + ly;
            for (int lx = -1; lx <= Chunk2D.Size; lx++)
            {
                int wx = baseX + lx;
                if (_structures.TryGetValue((wx, wy), out StructureTile current) &&
                    !current.IsDestroyed &&
                    WallAutotiler.CanConnectToWall(current.Category))
                {
                    WallConnectivityMask mask = WallAutotiler.ComputeConnectivity(wx, wy, _isConnectableDelegate);
                    _structures[(wx, wy)] = current.WithConnectivity(mask);
                }
            }
        }
    }

    internal void ApplyChunkNoRoof(int chunkX, int chunkY, IReadOnlyCollection<int> noRoofLocalIndices)
    {
        if (noRoofLocalIndices.Count == 0 && _noRoofTiles.IsEmpty)
        {
            return;
        }

        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                _ = _noRoofTiles.TryRemove((baseX + lx, baseY + ly), out _);
            }
        }

        foreach (int idx in noRoofLocalIndices)
        {
            if ((uint)idx < Chunk2D.Size * Chunk2D.Size)
            {
                int lx = idx % Chunk2D.Size;
                int ly = idx / Chunk2D.Size;
                _noRoofTiles[(baseX + lx, baseY + ly)] = 1;
            }
        }

        _roofCache.Clear();
        _ = Interlocked.Increment(ref _revision);
    }

    private bool IsConnectableAt(int x, int y) =>
        _structures.TryGetValue((x, y), out StructureTile neighbor) &&
        !neighbor.IsDestroyed &&
        WallAutotiler.CanConnectToWall(neighbor.Category);

    private void UpdateNeighborConnectivity(int centerX, int centerY)
    {
        Span<(int X, int Y)> neighbors =
        [
            (centerX, centerY - 1),
            (centerX + 1, centerY),
            (centerX, centerY + 1),
            (centerX - 1, centerY)
        ];

        for (int i = 0; i < neighbors.Length; i++)
        {
            (int nx, int ny) = neighbors[i];
            if (_structures.TryGetValue((nx, ny), out StructureTile neighbor) &&
                !neighbor.IsDestroyed &&
                WallAutotiler.CanConnectToWall(neighbor.Category))
            {
                WallConnectivityMask updatedMask = WallAutotiler.ComputeConnectivity(nx, ny, _isConnectableDelegate);
                _structures[(nx, ny)] = neighbor.WithConnectivity(updatedMask);
                _onConnectivityUpdated?.Invoke(nx, ny, updatedMask);
            }
        }
    }

    /// <summary>
    /// Creates the full-health tile of a structure type from the shipped catalog, for world generation that has no
    /// catalog of the host at hand.
    /// </summary>
    /// <param name="type">The structure type.</param>
    /// <returns>The default tile, or <see cref="StructureTile.Empty"/> for unknown types.</returns>
    public static StructureTile CreateBlueprint(StructureKind type) =>
        type != StructureKind.None && s_embeddedCatalog.Value.TryGet(type, out StructureDefinition definition)
            ? definition.CreateTile()
            : StructureTile.Empty;
}
