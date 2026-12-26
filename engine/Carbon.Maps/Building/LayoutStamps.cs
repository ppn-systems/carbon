// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Maps.Building;

/// <summary>
/// Which parts of a <see cref="BuildingGrid"/> changed their shape: a counter per cell, bumped when a piece in it is
/// placed, removed or destroyed (not by door or damage changes). Safe to ask from any thread.
/// </summary>
internal sealed class LayoutStamps
{
    private readonly ConcurrentDictionary<(int X, int Y), int> _cells = new();
    private int _revision;

    /// <summary>Gets a counter bumped with every cell.</summary>
    public int Revision => Volatile.Read(ref _revision);

    /// <summary>Sums the revisions of a cell rectangle; it grows exactly when a structure in it changes.</summary>
    public long StampOfCells(int minCellX, int minCellY, int maxCellX, int maxCellY)
    {
        long stamp = 0;
        for (int y = minCellY; y <= maxCellY; y++)
        {
            for (int x = minCellX; x <= maxCellX; x++)
            {
                stamp += _cells.GetValueOrDefault((x, y));
            }
        }

        return stamp;
    }

    public void Touch(int cellX, int cellY)
    {
        _ = _cells.AddOrUpdate((cellX, cellY), 1, static (_, revision) => revision + 1);
        _ = Interlocked.Increment(ref _revision);
    }
}
