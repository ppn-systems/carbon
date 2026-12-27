// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Rooms;

/// <summary>
/// Scores the decoration of closed rooms (ADR-092 D2) and remembers the result per tile until a structure in or around
/// that room is placed or removed. A warm lookup allocates nothing. Not thread-safe: one instance per owner thread.
/// </summary>
public sealed class RoomCosinessIndex
{
    private const int MaxRoomTiles = RoomDetector.DefaultMaxRoomTiles;

    // 200 players standing apart on open ground each hold one scan of MaxRoomTiles tiles; the rest is room for walkers.
    private const int TileCapacity = 1 << 17;
    private const int RegionCapacity = 1 << 12;

    private readonly BuildingGrid _grid;
    private readonly RecordBook _records;
    private readonly Dictionary<(int X, int Y), int> _regionByTile = new();
    private readonly List<Region> _regions = new();
    private readonly HashSet<(int X, int Y)> _visited = new(MaxRoomTiles * 6);
    private readonly (int X, int Y)[] _queue = new (int X, int Y)[MaxRoomTiles + 1];
    private readonly int[] _tilesByKind = new int[byte.MaxValue + 1];
    private StructureCatalog? _catalog;

    /// <summary>Initializes a new instance of the <see cref="RoomCosinessIndex"/> class.</summary>
    /// <param name="grid">Completed structures.</param>
    /// <param name="records">Ownership records of those structures.</param>
    public RoomCosinessIndex(BuildingGrid grid, RecordBook records)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _records = records ?? throw new ArgumentNullException(nameof(records));
    }

    /// <summary>Gets how many times a region has been flood-filled.</summary>
    public int ScanCount { get; private set; }

    /// <summary>Gets the cosiness of the closed room holding the tile.</summary>
    public RoomCosiness Get(int tileX, int tileY, StructureCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (_grid.StructureCount == 0 || _grid.IsRoomBoundaryAt(tileX, tileY))
        {
            return default;
        }

        if (!ReferenceEquals(catalog, _catalog))
        {
            this.Forget();
            _catalog = catalog;
        }

        if (_regionByTile.TryGetValue((tileX, tileY), out int id))
        {
            ref Region region = ref CollectionsMarshal.AsSpan(_regions)[id];
            if (this.IsCurrent(ref region))
            {
                return region.Result;
            }
        }

        return this.Scan(tileX, tileY, catalog);
    }

    private void Forget()
    {
        _regionByTile.Clear();
        _regions.Clear();
    }

    private bool IsCurrent(ref Region region)
    {
        // Nothing anywhere changed since the last check: skip summing the cells.
        int revision = _grid.Layout.Revision;
        if (region.CheckedRevision == revision)
        {
            return true;
        }

        if (region.Stamp != _grid.Layout.StampOfCells(region.MinCellX, region.MinCellY, region.MaxCellX, region.MaxCellY))
        {
            return false;
        }

        region.CheckedRevision = revision;
        return true;
    }

    // Breadth-first over the tiles inside walls and doors. More than MaxRoomTiles means open ground.
    private RoomCosiness Scan(int startX, int startY, StructureCatalog catalog)
    {
        this.ScanCount++;
        _visited.Clear();
        Array.Clear(_tilesByKind);
        _ = _visited.Add((startX, startY));
        _queue[0] = (startX, startY);
        int revision = _grid.Layout.Revision;
        int head = 0;
        int tail = 1;
        int minX = startX;
        int maxX = startX;
        int minY = startY;
        int maxY = startY;
        bool enclosed = true;
        ulong owner = 0;
        while (head < tail && enclosed)
        {
            (int x, int y) = _queue[head++];

            // The neighbours are examined too, walls included, so the area read is one tile wider than the queued tiles.
            minX = Math.Min(minX, x - 1);
            maxX = Math.Max(maxX, x + 1);
            minY = Math.Min(minY, y - 1);
            maxY = Math.Max(maxY, y + 1);
            if (_grid.TryGetStructure(x, y, out StructureTile tile) && tile.IsOccupied && !tile.IsDestroyed)
            {
                _tilesByKind[(byte)tile.Type]++;
            }

            enclosed = this.TryVisit(x, y - 1, ref tail, ref owner) &&
                this.TryVisit(x + 1, y, ref tail, ref owner) &&
                this.TryVisit(x, y + 1, ref tail, ref owner) &&
                this.TryVisit(x - 1, y, ref tail, ref owner);
        }

        RoomCosiness result = enclosed ? this.Score(catalog, owner) : default;
        this.Remember(tail, new Region(
            result,
            minX >> BuildingGrid.LayoutCellShift,
            minY >> BuildingGrid.LayoutCellShift,
            maxX >> BuildingGrid.LayoutCellShift,
            maxY >> BuildingGrid.LayoutCellShift,
            revision));
        return result;
    }

    private void Remember(int tiles, Region region)
    {
        if (_regions.Count >= RegionCapacity || _regionByTile.Count + tiles > TileCapacity)
        {
            this.Forget();
        }

        region.Stamp = _grid.Layout.StampOfCells(region.MinCellX, region.MinCellY, region.MaxCellX, region.MaxCellY);
        int id = _regions.Count;
        _regions.Add(region);
        for (int i = 0; i < tiles; i++)
        {
            _regionByTile[_queue[i]] = id;
        }
    }

    private bool TryVisit(int x, int y, ref int tail, ref ulong owner)
    {
        if (!_visited.Add((x, y)))
        {
            return true;
        }

        if (_grid.IsRoomBoundaryAt(x, y))
        {
            if (owner == 0 && _records.TryGetRecord(x, y, out StructureRecord record))
            {
                owner = record.OwnerId;
            }

            return true;
        }

        if (tail >= MaxRoomTiles)
        {
            return false;
        }

        _queue[tail++] = (x, y);
        return true;
    }

    // ADR-092 D2: the first piece of a kind counts in full, the second half, later ones nothing.
    private RoomCosiness Score(StructureCatalog catalog, ulong owner)
    {
        int halfPoints = 0;
        for (int kind = 1; kind < _tilesByKind.Length; kind++)
        {
            int tiles = _tilesByKind[kind];
            if (tiles == 0 || !catalog.TryGet((StructureKind)kind, out StructureDefinition definition) || definition.Cosiness == 0)
            {
                continue;
            }

            int pieces = tiles / (definition.Width * definition.Height);
            halfPoints += pieces >= 2 ? definition.Cosiness * 3 : pieces * definition.Cosiness * 2;
        }

        return new RoomCosiness(catalog.Rules.Cosiness.LevelOf(halfPoints), halfPoints, owner);
    }

    // What one scan found, shared by every tile it queued, and the layout cells its answer depends on.
    private struct Region(RoomCosiness result, int minCellX, int minCellY, int maxCellX, int maxCellY, int checkedRevision)
    {
        public readonly RoomCosiness Result = result;
        public readonly int MinCellX = minCellX;
        public readonly int MinCellY = minCellY;
        public readonly int MaxCellX = maxCellX;
        public readonly int MaxCellY = maxCellY;
        public int CheckedRevision = checkedRevision;
        public long Stamp;
    }
}
