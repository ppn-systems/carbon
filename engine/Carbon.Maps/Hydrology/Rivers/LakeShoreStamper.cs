// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Stamps the lakes of the routing grid onto a region's tiles, with shores warped so they do not follow the cells.</summary>
internal sealed class LakeShoreStamper
{
    private const float ShoreWarpCells = 0.45f;
    private const float ShoreWarpFrequency = 1f / 37f;
    private const float Threshold = LakeFinder.MinDepth * 0.5f;

    private readonly SimplexNoise2D _shoreWarp;

    public LakeShoreStamper(ulong seed) => _shoreWarp = new SimplexNoise2D(seed ^ 0x6C8E9CF570932BD5UL);

    public void Stamp(in WaterField field, in RoutingCells cells)
    {
        int cellCount = cells.Grid.CellCount;
        float[] depth = ArrayPool<float>.Shared.Rent(cellCount);
        float[] smooth = ArrayPool<float>.Shared.Rent(cellCount);
        try
        {
            Array.Clear(depth, 0, cellCount);
            Array.Clear(smooth, 0, cellCount);
            LakeExtent extent = LakeDepthCells.Measure(in cells, depth);
            if (extent.IsEmpty)
            {
                return;
            }

            LakeDepthCells.Smooth(cells.Grid.Side, extent, depth, smooth);

            // Reuse depth as "some lake within one cell": tiles far from any lake skip the warp noise.
            float[] near = depth;
            Array.Clear(near, 0, cellCount);
            LakeDepthCells.MarkNear(cells.Grid.Side, extent, smooth, near);
            this.StampTiles(in field, cells.Grid, extent, smooth, near);
        }
        finally
        {
            ArrayPool<float>.Shared.Return(depth);
            ArrayPool<float>.Shared.Return(smooth);
        }
    }

    private void StampTiles(in WaterField field, RoutingGrid grid, LakeExtent extent, float[] smooth, float[] near)
    {
        int x0 = field.OriginX;
        int y0 = field.OriginY;
        int tx0 = Math.Max(((grid.OriginX + extent.MinCx - 3) * RiverNetwork.Cell) - x0, 0);
        int tx1 = Math.Min(((grid.OriginX + extent.MaxCx + 4) * RiverNetwork.Cell) - x0, RiverNetwork.RegionSize - 1);
        int ty0 = Math.Max(((grid.OriginY + extent.MinCy - 3) * RiverNetwork.Cell) - y0, 0);
        int ty1 = Math.Min(((grid.OriginY + extent.MaxCy + 4) * RiverNetwork.Cell) - y0, RiverNetwork.RegionSize - 1);
        for (int ty = ty0; ty <= ty1; ty++)
        {
            float wy = y0 + ty + 0.5f;
            for (int tx = tx0; tx <= tx1; tx++)
            {
                float wx = x0 + tx + 0.5f;
                if (IsNearLake(grid, near, wx, wy))
                {
                    this.StampTile(in field, grid, smooth, (ty * RiverNetwork.RegionSize) + tx, wx, wy);
                }
            }
        }
    }

    private static bool IsNearLake(RoutingGrid grid, float[] near, float wx, float wy)
    {
        int g = grid.Side;
        int ncx = (int)MathF.Floor(((wx - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - grid.OriginX);
        int ncy = (int)MathF.Floor(((wy - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - grid.OriginY);
        return ncx >= 0 && ncy >= 0 && ncx < g - 1 && ncy < g - 1 &&
            !(near[(ncy * g) + ncx] <= 0f && near[(ncy * g) + ncx + 1] <= 0f &&
              near[((ncy + 1) * g) + ncx] <= 0f && near[((ncy + 1) * g) + ncx + 1] <= 0f);
    }

    private void StampTile(in WaterField field, RoutingGrid grid, float[] smooth, int index, float wx, float wy)
    {
        // The cell grid is coarse (16 tiles): warping the sample point with world-space noise bends shores that would
        // otherwise follow straight cell rows and columns.
        int g = grid.Side;
        float warpX = _shoreWarp.Evaluate(wx * ShoreWarpFrequency, wy * ShoreWarpFrequency) * ShoreWarpCells;
        float warpY = _shoreWarp.Evaluate((wx * ShoreWarpFrequency) + 71.3f, (wy * ShoreWarpFrequency) - 37.9f) * ShoreWarpCells;
        float v = ((wy - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - grid.OriginY + warpY;
        int cy = (int)MathF.Floor(v);
        float u = ((wx - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - grid.OriginX + warpX;
        int cx = (int)MathF.Floor(u);
        if (cx < 0 || cx >= g - 1 || cy < 0 || cy >= g - 1)
        {
            return;
        }

        float fy = v - cy;
        float fx = u - cx;
        float d00 = smooth[(cy * g) + cx];
        float d10 = smooth[(cy * g) + cx + 1];
        float d01 = smooth[((cy + 1) * g) + cx];
        float d11 = smooth[((cy + 1) * g) + cx + 1];
        if (d00 <= 0f && d10 <= 0f && d01 <= 0f && d11 <= 0f)
        {
            return;
        }

        float top = d00 + ((d10 - d00) * fx);
        float bottom = d01 + ((d11 - d01) * fx);
        float d = top + ((bottom - top) * fy);
        if (d >= Threshold)
        {
            // Lakes deepen with the depth of their basin, from the waterline to a deep heart.
            field.StoreDistance(index, 0f);
            float k = Math.Clamp((d - Threshold) / (LakeFinder.MaxDepth - Threshold), 0f, 1f);
            field.StoreDepth(index, WaterDepth.MaxInlandDepth * k);
            return;
        }

        float gx = (d10 - d00 + ((d11 - d01 - (d10 - d00)) * fy)) / RiverNetwork.Cell;
        float gy = (bottom - top) / RiverNetwork.Cell;
        float grad = MathF.Max(MathF.Sqrt((gx * gx) + (gy * gy)), 1e-6f);
        field.StoreDistance(index, 2.25f + ((Threshold - d) / grad));
    }
}
