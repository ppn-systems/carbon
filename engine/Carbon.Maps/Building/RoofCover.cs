// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building;

/// <summary>
/// Which tiles of a <see cref="BuildingGrid"/> are under a roof: the marks that keep ground open to the sky (ADR-046), the
/// cells that hold something a roof can rest on, the answers already worked out and the search that works one out. The
/// grid tells it what stands where; it changes no piece. Safe to ask from any thread.
/// </summary>
public sealed class RoofCover
{
    private const int CachedAnswers = 16_384;

    private readonly BuildingGrid _grid;
    private readonly ConcurrentDictionary<(int X, int Y), byte> _supportCells = new();
    private readonly ConcurrentDictionary<(int X, int Y), bool> _answers = new();
    private readonly ConcurrentDictionary<(int X, int Y), byte> _openToSky = new();
    private readonly Func<int, int, bool> _supportsRoof;
    private readonly Func<int, int, bool> _isRoomBoundary;

    internal RoofCover(BuildingGrid grid)
    {
        _grid = grid;
        _supportsRoof = this.SupportsRoofAt;
        _isRoomBoundary = grid.IsRoomBoundaryAt;
    }

    /// <summary>Gets whether the tile is under a roof.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> under a roof.</returns>
    public bool IsRoofedAt(int worldTileX, int worldTileY)
    {
        if (_grid.StructureCount == 0 ||
            this.IsNoRoofAt(worldTileX, worldTileY) ||
            !this.HasSupportNear(worldTileX, worldTileY))
        {
            return false;
        }

        if (_answers.TryGetValue((worldTileX, worldTileY), out bool cached))
        {
            return cached;
        }

        bool roofed = this.Search(worldTileX, worldTileY);
        if (_answers.Count >= CachedAnswers)
        {
            _answers.Clear();
        }

        _answers[(worldTileX, worldTileY)] = roofed;
        return roofed;
    }

    /// <summary>Gets whether the tile is marked as an explicit open-sky no-roof zone (ADR-046).</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> when marked.</returns>
    public bool IsNoRoofAt(int worldTileX, int worldTileY) => _openToSky.ContainsKey((worldTileX, worldTileY));

    /// <summary>Gets whether what stands on the tile can carry a roof.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><see langword="true"/> for an intact support.</returns>
    public bool SupportsRoofAt(int worldTileX, int worldTileY) =>
        _grid.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && structure.SupportsRoof;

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
                    RoomDetector.CollectRoom(worldTileX + dx, worldTileY + dy, _isRoomBoundary, tiles);
                }
            }
        }
    }

    // Marks or clears a tile as open to the sky; false when it was so already.
    internal bool Mark(int worldTileX, int worldTileY, bool openToSky) => openToSky
        ? _openToSky.TryAdd((worldTileX, worldTileY), 1)
        : _openToSky.TryRemove((worldTileX, worldTileY), out _);

    // Replaces the marks of a chunk; false when there were none and there are none.
    internal bool ImportMarks(int chunkX, int chunkY, IReadOnlyCollection<int> localIndices)
    {
        if (localIndices.Count == 0 && _openToSky.IsEmpty)
        {
            return false;
        }

        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                _ = _openToSky.TryRemove((baseX + lx, baseY + ly), out _);
            }
        }

        foreach (int index in localIndices)
        {
            if ((uint)index < Chunk2D.Size * Chunk2D.Size)
            {
                _openToSky[(baseX + (index % Chunk2D.Size), baseY + (index / Chunk2D.Size))] = 1;
            }
        }

        return true;
    }

    // Takes note of what stands on a tile: a cell that ever held a support is searched for roofs.
    internal void Note(int worldTileX, int worldTileY, in StructureTile tile)
    {
        if (tile.SupportsRoof || tile.HasRoof)
        {
            _supportCells[(worldTileX >> BuildingGrid.LayoutCellShift, worldTileY >> BuildingGrid.LayoutCellShift)] = 1;
        }
    }

    // Drops every answer worked out so far.
    internal void Forget() => _answers.Clear();

    private bool HasSupportNear(int worldTileX, int worldTileY)
    {
        if (_supportCells.IsEmpty)
        {
            return false;
        }

        int minBx = (worldTileX - RoomDetector.DefaultMaxRoofSpan) >> BuildingGrid.LayoutCellShift;
        int maxBx = (worldTileX + RoomDetector.DefaultMaxRoofSpan) >> BuildingGrid.LayoutCellShift;
        int minBy = (worldTileY - RoomDetector.DefaultMaxRoofSpan) >> BuildingGrid.LayoutCellShift;
        int maxBy = (worldTileY + RoomDetector.DefaultMaxRoofSpan) >> BuildingGrid.LayoutCellShift;
        for (int by = minBy; by <= maxBy; by++)
        {
            for (int bx = minBx; bx <= maxBx; bx++)
            {
                if (_supportCells.ContainsKey((bx, by)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool Search(int worldTileX, int worldTileY)
    {
        if (_grid.TryGetStructure(worldTileX, worldTileY, out StructureTile structure) && !structure.IsDestroyed)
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

        return this.IsInteriorRoofed(worldTileX, worldTileY);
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
                if (!_grid.IsRoomBoundaryAt(nx, ny) && this.IsInteriorRoofed(nx, ny))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsInteriorRoofed(int worldTileX, int worldTileY) =>
        RoomDetector.IsTileRoofed(worldTileX, worldTileY, _supportsRoof) &&
        RoomDetector.IsTileEnclosed(worldTileX, worldTileY, _isRoomBoundary);
}
