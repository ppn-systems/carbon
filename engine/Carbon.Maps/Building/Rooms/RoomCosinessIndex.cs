// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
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
    private const int CacheCapacity = 8192;

    private readonly BuildingGrid _grid;
    private readonly ConstructionLedger _ledger;
    private readonly Dictionary<(int X, int Y), Entry> _cache = new(CacheCapacity);
    private readonly HashSet<(int X, int Y)> _visited = new(MaxRoomTiles * 6);
    private readonly (int X, int Y)[] _queue = new (int X, int Y)[MaxRoomTiles + 1];
    private readonly int[] _tilesByKind = new int[byte.MaxValue + 1];
    private StructureCatalog? _catalog;

    /// <summary>Initializes a new instance of the <see cref="RoomCosinessIndex"/> class.</summary>
    /// <param name="grid">Completed structures.</param>
    /// <param name="ledger">Ownership records of those structures.</param>
    public RoomCosinessIndex(BuildingGrid grid, ConstructionLedger ledger)
    {
        _grid = grid ?? throw new ArgumentNullException(nameof(grid));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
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
            _cache.Clear();
            _catalog = catalog;
        }

        if (_cache.TryGetValue((tileX, tileY), out Entry cached) && cached.Stamp == this.StampOf(in cached))
        {
            return cached.Result;
        }

        return this.Scan(tileX, tileY, catalog);
    }

    private long StampOf(in Entry entry) => entry.Enclosed
        ? _grid.LayoutStampOfCells(entry.MinCellX, entry.MinCellY, entry.MaxCellX, entry.MaxCellY)
        : _grid.LayoutRevision;

    // Breadth-first over the tiles inside walls and doors. More than MaxRoomTiles means open ground.
    private RoomCosiness Scan(int startX, int startY, StructureCatalog catalog)
    {
        this.ScanCount++;
        _visited.Clear();
        Array.Clear(_tilesByKind);
        _ = _visited.Add((startX, startY));
        _queue[0] = (startX, startY);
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
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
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

        // The walls sit one tile outside the interior, so their cells are part of what the result depends on.
        Entry entry = new(
            result,
            enclosed,
            (minX - 1) >> BuildingGrid.LayoutCellShift,
            (minY - 1) >> BuildingGrid.LayoutCellShift,
            (maxX + 1) >> BuildingGrid.LayoutCellShift,
            (maxY + 1) >> BuildingGrid.LayoutCellShift,
            Stamp: 0);
        entry = entry with { Stamp = this.StampOf(in entry) };
        if (_cache.Count + tail > CacheCapacity)
        {
            _cache.Clear();
        }

        for (int i = 0; i < tail; i++)
        {
            _cache[_queue[i]] = entry;
        }

        return result;
    }

    private bool TryVisit(int x, int y, ref int tail, ref ulong owner)
    {
        if (!_visited.Add((x, y)))
        {
            return true;
        }

        if (_grid.IsRoomBoundaryAt(x, y))
        {
            if (owner == 0 && _ledger.TryGetRecord(x, y, out StructureRecord record))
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

    private readonly record struct Entry(RoomCosiness Result, bool Enclosed, int MinCellX, int MinCellY, int MaxCellX, int MaxCellY, long Stamp);
}
