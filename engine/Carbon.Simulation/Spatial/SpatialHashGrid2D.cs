// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Physics.Shapes;

namespace Carbon.Simulation.Spatial;

/// <summary>
/// High-performance, zero-allocation 2D spatial hash grid for Area of Interest (AoI) and entity collision broadphase.
/// Partitions continuous 2D space into uniform square cells and supports multi-cell registration for large colliders.
/// </summary>
public sealed class SpatialHashGrid2D
{
    // Far beyond any map, and far enough from int.MaxValue that a `<=` walk over cells cannot wrap and run forever.
    private const float MaxCell = 1 << 30;

    private readonly float _cellSize;
    private readonly float _invCellSize;
    // The cells and the occupancy words are found by CellCoord.HashKey.
    private readonly CellTable<CellOccupants> _cells = new(4096);
    private readonly CellOccupancy _occupancy = new();
    private readonly CellBoundsTable _entityBounds = new();
    private readonly Stack<List<int>> _bucketPool = new(256);

    /// <summary>
    /// Gets the dimension size of each cell in world units.
    /// </summary>
    public float CellSize => _cellSize;

    /// <summary>
    /// Gets the total number of tracked entities in the grid.
    /// </summary>
    public int EntityCount => _entityBounds.Count;

    /// <summary>
    /// Initializes a new instance of the <see cref="SpatialHashGrid2D"/> class.
    /// </summary>
    /// <param name="cellSize">Width and height of each spatial cell in world units (e.g. 32f or 64f).</param>
    public SpatialHashGrid2D(float cellSize = 32f)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellSize, nameof(cellSize));

        _cellSize = cellSize;
        _invCellSize = 1f / cellSize;
    }

    /// <summary>
    /// Converts a continuous 2D world position into integer cell coordinates.
    /// </summary>
    /// <param name="position">Continuous world position.</param>
    /// <returns>Discrete cell coordinate.</returns>
    public CellCoord WorldToCell(Vector2 position)
    {
        int cx = ToCell(position.X * _invCellSize);
        int cy = ToCell(position.Y * _invCellSize);
        return new CellCoord(cx, cy);
    }

    private static int ToCell(float cells) => float.IsNaN(cells) ? 0 : (int)Math.Clamp(MathF.Floor(cells), -MaxCell, MaxCell);

    /// <summary>
    /// Puts an entity into every cell its world-space bounds overlap, and takes it out of those it left.
    /// </summary>
    /// <param name="entityId">Entity slot, not negative. The grid keeps room for every slot up to the highest it was given.</param>
    /// <param name="worldBounds">Current world-space AABB bounds.</param>
    /// <returns><see langword="true"/> if any occupied cell changed; otherwise, <see langword="false"/>.</returns>
    public bool Update(int entityId, in Aabb2D worldBounds) =>
        this.UpdateBounds(entityId, this.WorldToCell(worldBounds.Min), this.WorldToCell(worldBounds.Max));

    /// <summary>
    /// Removes an entity from the grid.
    /// </summary>
    /// <param name="entityId">Unique integer entity identifier.</param>
    /// <returns><see langword="true"/> if removed; otherwise, <see langword="false"/>.</returns>
    public bool Remove(int entityId)
    {
        if (_entityBounds.Remove(entityId, out CellBounds bounds))
        {
            for (int cy = bounds.Min.Y; cy <= bounds.Max.Y; cy++)
            {
                for (int cx = bounds.Min.X; cx <= bounds.Max.X; cx++)
                {
                    this.RemoveEntityFromCell(new CellCoord(cx, cy), entityId);
                }
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Queries all entities residing within a Chebyshev cell radius around <paramref name="centerCell"/>.
    /// Hot-path zero allocation: outputs unique entity IDs into user-provided <see cref="Span{T}"/>.
    /// </summary>
    /// <param name="centerCell">Center cell coordinate.</param>
    /// <param name="cellRadius">Non-negative Chebyshev radius in cells (1 = 3x3 neighborhood).</param>
    /// <param name="resultsBuffer">Output span to write found entity IDs.</param>
    /// <param name="count">Output total count of entities written.</param>
    public void QueryCellRadius(in CellCoord centerCell, int cellRadius, Span<int> resultsBuffer, out int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cellRadius);

        CellCoord minCell = new(centerCell.X - cellRadius, centerCell.Y - cellRadius);
        CellCoord maxCell = new(centerCell.X + cellRadius, centerCell.Y + cellRadius);
        this.QueryRegion(in minCell, in maxCell, resultsBuffer, out count);
    }

    /// <summary>
    /// Queries all entities residing inside an inclusive rectangular range of spatial cells.
    /// Hot-path zero allocation: outputs unique entity IDs into user-provided <see cref="Span{T}"/>.
    /// </summary>
    /// <param name="minCell">Minimum inclusive cell coordinate.</param>
    /// <param name="maxCell">Maximum inclusive cell coordinate.</param>
    /// <param name="resultsBuffer">Output span to write found entity IDs.</param>
    /// <param name="count">Output total count of entities written.</param>
    public void QueryRegion(in CellCoord minCell, in CellCoord maxCell, Span<int> resultsBuffer, out int count)
    {
        count = 0;
        int maxCapacity = resultsBuffer.Length;
        if (maxCapacity <= 0 || _entityBounds.Count == 0 || maxCell.X < minCell.X || maxCell.Y < minCell.Y)
        {
            return;
        }

        long spanX = (long)maxCell.X - minCell.X + 1L;
        long spanY = (long)maxCell.Y - minCell.Y + 1L;
        if (spanX > 8 && spanY > 8 && _entityBounds.Count < spanX * spanY)
        {
            count = _entityBounds.CollectOverlapping(new CellBounds(minCell, maxCell), resultsBuffer);
            return;
        }

        // Rows bottom to top, cells left to right: the order results are written in is part of simulation behaviour.
        int minWord = minCell.X >> 6;
        int maxWord = maxCell.X >> 6;
        for (int cy = minCell.Y; cy <= maxCell.Y; cy++)
        {
            for (int word = minWord; word <= maxWord; word++)
            {
                if (!_occupancy.TryGetWord(word, cy, out ulong occupied))
                {
                    continue;
                }

                if (word == minWord)
                {
                    occupied &= ulong.MaxValue << (minCell.X & 63);
                }

                if (word == maxWord)
                {
                    occupied &= ulong.MaxValue >> (63 - (maxCell.X & 63));
                }

                for (; occupied != 0UL; occupied &= occupied - 1UL)
                {
                    int cx = (word << 6) + BitOperations.TrailingZeroCount(occupied);
                    _ = _cells.TryGet(new CellCoord(cx, cy).HashKey, out CellOccupants occupants);
                    int only = occupants.Only;
                    ReadOnlySpan<int> bucket = occupants.All is null
                        ? new ReadOnlySpan<int>(in only)
                        : CollectionsMarshal.AsSpan(occupants.All);
                    for (int i = 0; i < bucket.Length; i++)
                    {
                        int id = bucket[i];
                        if (_entityBounds.TryGetSpanning(id, out CellBounds bounds))
                        {
                            // Emit a multi-cell entity only at its unique top-left intersection cell.
                            int firstX = Math.Max(bounds.Min.X, minCell.X);
                            int firstY = Math.Max(bounds.Min.Y, minCell.Y);
                            if (cx != firstX || cy != firstY)
                            {
                                continue;
                            }
                        }

                        if (count < maxCapacity)
                        {
                            resultsBuffer[count++] = id;
                        }
                        else
                        {
                            return;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Queries entities whose spatial cells intersect a circular area.
    /// </summary>
    /// <param name="center">World circle center.</param>
    /// <param name="radius">Search radius in world units.</param>
    /// <param name="resultsBuffer">Output span to write found entity IDs.</param>
    /// <param name="count">Output total count of entities written.</param>
    public void QueryRadius(Vector2 center, float radius, Span<int> resultsBuffer, out int count)
    {
        CellCoord minCoord = this.WorldToCell(new Vector2(center.X - radius, center.Y - radius));
        CellCoord maxCoord = this.WorldToCell(new Vector2(center.X + radius, center.Y + radius));
        this.QueryRegion(in minCoord, in maxCoord, resultsBuffer, out count);
    }

    private bool UpdateBounds(int entityId, CellCoord newMin, CellCoord newMax)
    {
        if (_entityBounds.TryGet(entityId, out CellBounds oldBounds))
        {
            if (oldBounds.Min == newMin && oldBounds.Max == newMax)
            {
                return false;
            }

            for (int cy = oldBounds.Min.Y; cy <= oldBounds.Max.Y; cy++)
            {
                for (int cx = oldBounds.Min.X; cx <= oldBounds.Max.X; cx++)
                {
                    if (!ContainsCell(newMin, newMax, cx, cy))
                    {
                        this.RemoveEntityFromCell(new CellCoord(cx, cy), entityId);
                    }
                }
            }

            for (int cy = newMin.Y; cy <= newMax.Y; cy++)
            {
                for (int cx = newMin.X; cx <= newMax.X; cx++)
                {
                    if (!ContainsCell(oldBounds.Min, oldBounds.Max, cx, cy))
                    {
                        this.AddEntityToCell(new CellCoord(cx, cy), entityId);
                    }
                }
            }
        }
        else
        {
            for (int cy = newMin.Y; cy <= newMax.Y; cy++)
            {
                for (int cx = newMin.X; cx <= newMax.X; cx++)
                {
                    this.AddEntityToCell(new CellCoord(cx, cy), entityId);
                }
            }
        }

        _entityBounds.Set(entityId, new CellBounds(newMin, newMax));
        return true;
    }

    private static bool ContainsCell(in CellCoord min, in CellCoord max, int x, int y) =>
        x >= min.X && x <= max.X && y >= min.Y && y <= max.Y;

    private void AddEntityToCell(CellCoord cell, int entityId)
    {
        ulong key = cell.HashKey;
        if (!_cells.TryGet(key, out CellOccupants occupants))
        {
            _cells.Set(key, new CellOccupants(entityId, null));
            _occupancy.Occupy(cell);
            return;
        }

        List<int>? all = occupants.All;
        if (all is null)
        {
            all = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>(16);
            all.Add(occupants.Only);
            _cells.Set(key, new CellOccupants(occupants.Only, all));
        }

        all.Add(entityId);
    }

    private void RemoveEntityFromCell(CellCoord cell, int entityId)
    {
        ulong key = cell.HashKey;
        if (!_cells.TryGet(key, out CellOccupants occupants))
        {
            return;
        }

        if (occupants.All is { } all)
        {
            _ = all.Remove(entityId);
            if (all.Count == 1)
            {
                _cells.Set(key, new CellOccupants(all[0], null));
                all.Clear();
                _bucketPool.Push(all);
            }
        }
        else if (occupants.Only == entityId)
        {
            _cells.Remove(key);
            _occupancy.Vacate(cell);
        }
    }
}
