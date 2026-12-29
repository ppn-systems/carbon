// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Landmarks;

/// <summary>The nearest of the things that are placed at most one to a square cell, such as villages and outposts.</summary>
internal static class SiteSearch
{
    /// <summary>
    /// Looks at the cells within <paramref name="cellRadius"/> of the one holding the tile, ring by ring, and stops once no
    /// farther cell can hold anything nearer. It may resolve many cells: keep it off the frame and the tick.
    /// </summary>
    /// <param name="cellTiles">Edge of a cell in tiles.</param>
    /// <param name="fromX">Tile X to search from.</param>
    /// <param name="fromY">Tile Y to search from.</param>
    /// <param name="cellRadius">The farthest ring of cells.</param>
    /// <param name="at">Gets what a cell holds.</param>
    /// <param name="tileOf">Gets the tile of what is sought, or <see langword="null"/> when the cell holds none.</param>
    /// <param name="nearest">What was found.</param>
    public static bool TryFindNearest<TSite>(
        int cellTiles,
        int fromX,
        int fromY,
        int cellRadius,
        Func<int, int, TSite> at,
        Func<TSite, (int X, int Y)?> tileOf,
        out TSite nearest)
        where TSite : struct
    {
        int centerX = DeterministicMath.FloorDiv(fromX, cellTiles);
        int centerY = DeterministicMath.FloorDiv(fromY, cellTiles);
        long best = long.MaxValue;
        nearest = default;
        for (int ring = 0; ring <= cellRadius; ring++)
        {
            // A cell this far out holds nothing nearer than its near edge.
            long edge = Math.Max(0, ring - 1) * (long)cellTiles;
            if (best != long.MaxValue && edge * edge > best)
            {
                break;
            }

            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                    {
                        continue;
                    }

                    TSite site = at(centerX + dx, centerY + dy);
                    if (tileOf(site) is not { } tile)
                    {
                        continue;
                    }

                    long x = tile.X - (long)fromX;
                    long y = tile.Y - (long)fromY;
                    if ((x * x) + (y * y) < best)
                    {
                        best = (x * x) + (y * y);
                        nearest = site;
                    }
                }
            }
        }

        return best != long.MaxValue;
    }
}
