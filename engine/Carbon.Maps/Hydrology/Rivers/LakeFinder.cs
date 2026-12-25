// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Finds the cells lakes cover: the flooded basins rivers run through, and their shallow rims.</summary>
internal static class LakeFinder
{
    /// <summary>Flooded depth from which a cell a river crosses belongs to a lake.</summary>
    public const float MinDepth = 0.008f;

    /// <summary>Flooded depth beyond which a basin is no lake.</summary>
    public const float MaxDepth = 0.045f;

    // Any cell the priority flood raised (by at least one FillEpsilon) is under the basin's spill level.
    private const float FloodedDepth = RiverNetworkRouting.FillEpsilon * 0.5f;

    // How many cells of a lake basin's shallow rim join the lake.
    private const int RimCells = 2;
    private const int MaxRadiusCells = 24;

    /// <summary>Writes <see cref="RoutingCells.IsLake"/> from the traced rivers and the filled relief.</summary>
    public static void Find(in RoutingCells cells)
    {
        Array.Clear(cells.IsLake, 0, cells.Grid.CellCount);
        FloodBasins(in cells);
        GrowRims(in cells);
    }

    // Bounded depression lakes along river courses (prevents cross-region infinite flood-fill seams).
    private static void FloodBasins(in RoutingCells cells)
    {
        int cellCount = cells.Grid.CellCount;
        Stack<int> pending = new();
        for (int c = 0; c < cellCount; c++)
        {
            float d0 = cells.Filled[c] - cells.Relief[c];
            if (cells.Flow[c] == 0 || cells.IsLake[c] || d0 < MinDepth || d0 > MaxDepth)
            {
                continue;
            }

            Flood(in cells, c, pending);
        }
    }

    private static void Flood(in RoutingCells cells, int origin, Stack<int> pending)
    {
        int g = cells.Grid.Side;
        int originX = origin % g;
        int originY = origin / g;
        cells.IsLake[origin] = true;
        pending.Push(origin);
        while (pending.Count > 0)
        {
            int k = pending.Pop();
            int kx = k % g;
            int ky = k / g;
            for (int i = 0; i < 4; i++)
            {
                int nx = kx + RiverNetworkRouting.D8[i].Dx;
                int ny = ky + RiverNetworkRouting.D8[i].Dy;
                if (nx < 0 || ny < 0 || nx >= g || ny >= g)
                {
                    continue;
                }

                if (Math.Max(Math.Abs(nx - originX), Math.Abs(ny - originY)) > MaxRadiusCells)
                {
                    continue;
                }

                int n = (ny * g) + nx;
                float dn = cells.Filled[n] - cells.Relief[n];
                if (!cells.IsLake[n] && dn >= MinDepth && dn <= MaxDepth)
                {
                    cells.IsLake[n] = true;
                    pending.Push(n);
                }
            }
        }
    }

    // The shallow rim of a lake basin (flooded, but shallower than MinDepth) joins the lake for a couple of cells.
    // Rivers crossing a filled flat follow the fill's epsilon gradient in rigid straight D8 lines; on a rim left dry
    // they showed as long ruler-straight channels running beside the lake shore.
    private static void GrowRims(in RoutingCells cells)
    {
        int g = cells.Grid.Side;
        int cellCount = cells.Grid.CellCount;
        bool[] isLake = cells.IsLake;
        List<int> rim = new(64);
        for (int pass = 0; pass < RimCells; pass++)
        {
            rim.Clear();
            for (int c = 0; c < cellCount; c++)
            {
                float dc = cells.Filled[c] - cells.Relief[c];
                if (isLake[c] || dc < FloodedDepth || dc > MaxDepth)
                {
                    continue;
                }

                int cx = c % g;
                int cy = c / g;
                if ((cx > 0 && isLake[c - 1]) || (cx < g - 1 && isLake[c + 1]) ||
                    (cy > 0 && isLake[c - g]) || (cy < g - 1 && isLake[c + g]))
                {
                    rim.Add(c);
                }
            }

            for (int i = 0; i < rim.Count; i++)
            {
                isLake[rim[i]] = true;
            }
        }
    }
}
