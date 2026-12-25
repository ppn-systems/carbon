// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>The steps that turn the lake cells of a routing grid into the depths a shore is sampled from.</summary>
internal static class LakeDepthCells
{
    /// <summary>Writes the depth of every lake cell into <paramref name="depth"/>, which must be clear.</summary>
    /// <returns>Where the lake cells lie.</returns>
    public static LakeExtent Measure(in RoutingCells cells, float[] depth)
    {
        int g = cells.Grid.Side;
        int cellCount = cells.Grid.CellCount;
        int minCx = g;
        int minCy = g;
        int maxCx = -1;
        int maxCy = -1;
        for (int c = 0; c < cellCount; c++)
        {
            if (!cells.IsLake[c])
            {
                continue;
            }

            // Every lake cell is at least MinDepth deep, so the shore encloses the shallow rim as well.
            depth[c] = MathF.Max(cells.Filled[c] - cells.Relief[c], LakeFinder.MinDepth);
            minCx = Math.Min(minCx, c % g);
            maxCx = Math.Max(maxCx, c % g);
            minCy = Math.Min(minCy, c / g);
            maxCy = Math.Max(maxCy, c / g);
        }

        return new LakeExtent(minCx, maxCx, minCy, maxCy);
    }

    /// <summary>Blurs the depths round the lakes with a 3 by 3 kernel into <paramref name="smooth"/>, which must be clear.</summary>
    public static void Smooth(int side, LakeExtent extent, float[] depth, float[] smooth)
    {
        for (int cy = Math.Max(extent.MinCy - 2, 1); cy <= Math.Min(extent.MaxCy + 2, side - 2); cy++)
        {
            for (int cx = Math.Max(extent.MinCx - 2, 1); cx <= Math.Min(extent.MaxCx + 2, side - 2); cx++)
            {
                float sum = 0f;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        float w = (dx == 0 ? 2f : 1f) * (dy == 0 ? 2f : 1f);
                        sum += depth[((cy + dy) * side) + cx + dx] * w;
                    }
                }

                smooth[(cy * side) + cx] = sum / 16f;
            }
        }
    }

    /// <summary>Writes into <paramref name="near"/>, which must be clear, whether some lake lies within one cell.</summary>
    public static void MarkNear(int side, LakeExtent extent, float[] smooth, float[] near)
    {
        for (int cy = Math.Max(extent.MinCy - 3, 1); cy <= Math.Min(extent.MaxCy + 3, side - 2); cy++)
        {
            for (int cx = Math.Max(extent.MinCx - 3, 1); cx <= Math.Min(extent.MaxCx + 3, side - 2); cx++)
            {
                float m = 0f;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        m = MathF.Max(m, smooth[((cy + dy) * side) + cx + dx]);
                    }
                }

                near[(cy * side) + cx] = m;
            }
        }
    }
}
