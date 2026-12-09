// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Tile-level distance and depth stamping for Catmull-Rom river stretches, terminal pools, and warped lake shores.
/// </summary>
internal static class RiverNetworkStamper
{
    public const float Quantum = 16f;
    public const float MaxStampedDistance = 12.5f;
    public const float BaseHalfWidth = 2.2f;
    public const float HeadwaterHalfWidth = 1.25f;
    public const float HalfWidthPerSqrtFlow = 1.7f;
    public const float MaxHalfWidth = 18f;
    public const float MinPoolRadius = 6f;
    public const float MinBankScale = 0.85f;
    public const float MaxBankScale = 2.6f;
    public const float LakeDepth = 0.008f;
    public const float MaxLakeDepth = 0.045f;

    private const float ShoreWarpCells = 0.45f;
    private const float ShoreWarpFrequency = 1f / 37f;

    public static (float X, float Y) CellPoint(ulong seed, int index, int g, int gx0, int gy0)
    {
        int cx = gx0 + (index % g);
        int cy = gy0 + (index / g);
        ulong h = SpatialHash.Hash(seed ^ 0x2B7E151628AED2A6UL, cx, cy);
        float jx = (((h & 0xFFFF) / 65535f) - 0.5f) * (RiverNetwork.Cell * 0.45f);
        float jy = ((((h >> 16) & 0xFFFF) / 65535f) - 0.5f) * (RiverNetwork.Cell * 0.45f);
        return ((cx * RiverNetwork.Cell) + (RiverNetwork.Cell * 0.5f) + jx, (cy * RiverNetwork.Cell) + (RiverNetwork.Cell * 0.5f) + jy);
    }

    public static float CatmullRom(float p0, float p1, float p2, float p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1) + ((p2 - p0) * t) + (((2f * p0) - (5f * p1) + (4f * p2) - p3) * t2) + (((3f * p1) - p0 - (3f * p2) + p3) * t3));
    }

    // Rivers widen downstream with the number of springs feeding them, and flare at the estuary.
    public static float HalfWidth(int flow, float mouth) =>
        MathF.Min((BaseHalfWidth + (HalfWidthPerSqrtFlow * MathF.Sqrt(Math.Max(flow, 1)))) * mouth, MaxHalfWidth);

    // Beyond the water's edge, distance is counted in bank widths, so the field keeps its old meaning
    // (<= RiverChannel is water, RiparianReach is the valley edge) and wide rivers keep natural banks.
    public static float BankScale(float halfWidth) =>
        Math.Clamp(halfWidth / WorldConstants.RiverChannel, MinBankScale, MaxBankScale);

    // Stamps one cell-to-cell stretch of river, a Catmull-Rom curve given as a polyline, in a single pass over its
    // bounding box: each tile is measured against the nearest piece of the polyline (one box, not one per piece,
    // which overlapped about sixfold). The half-width runs linearly from ha to hb along the stretch.
    public static void StampCurve(
        ulong seed,
        byte[] field,
        byte[] depthField,
        int x0,
        int y0,
        ReadOnlySpan<float> curveX,
        ReadOnlySpan<float> curveY,
        float ha,
        float hb)
    {
        float maxHalf = MathF.Max(ha, hb);
        float reach = maxHalf + ((MaxStampedDistance - WorldConstants.RiverChannel) * BankScale(maxHalf));
        float loX = float.MaxValue;
        float hiX = float.MinValue;
        float loY = float.MaxValue;
        float hiY = float.MinValue;
        for (int i = 0; i < curveX.Length; i++)
        {
            loX = MathF.Min(loX, curveX[i]);
            hiX = MathF.Max(hiX, curveX[i]);
            loY = MathF.Min(loY, curveY[i]);
            hiY = MathF.Max(hiY, curveY[i]);
        }

        int minX = Math.Max((int)MathF.Floor(loX - reach) - x0, 0);
        int maxX = Math.Min((int)MathF.Ceiling(hiX + reach) - x0, RiverNetwork.RegionSize - 1);
        int minY = Math.Max((int)MathF.Floor(loY - reach) - y0, 0);
        int maxY = Math.Min((int)MathF.Ceiling(hiY + reach) - y0, RiverNetwork.RegionSize - 1);
        if (minX > maxX || minY > maxY)
        {
            return;
        }

        int pieces = curveX.Length - 1;
        float reachSq = reach * reach;

        // Each row only needs the span the curve's reach covers there: the union of discs round the polyline
        // points, widened by the longest piece so the discs cover the pieces between them.
        float longest = 0f;
        for (int i = 0; i < pieces; i++)
        {
            float dx = curveX[i + 1] - curveX[i];
            float dy = curveY[i + 1] - curveY[i];
            longest = MathF.Max(longest, (dx * dx) + (dy * dy));
        }

        float cover = reach + (0.5f * MathF.Sqrt(longest)) + 1f;
        float coverSq = cover * cover;
        for (int ty = minY; ty <= maxY; ty++)
        {
            int worldY = y0 + ty;
            float py = worldY + 0.5f;
            int row = ty * RiverNetwork.RegionSize;
            float spanLo = float.MaxValue;
            float spanHi = float.MinValue;
            for (int i = 0; i < curveX.Length; i++)
            {
                float oy = py - curveY[i];
                float sq = coverSq - (oy * oy);
                if (sq > 0f)
                {
                    float half = MathF.Sqrt(sq);
                    spanLo = MathF.Min(spanLo, curveX[i] - half);
                    spanHi = MathF.Max(spanHi, curveX[i] + half);
                }
            }

            int rowMinX = Math.Max(minX, (int)MathF.Floor(spanLo) - x0);
            int rowMaxX = Math.Min(maxX, (int)MathF.Ceiling(spanHi) - x0);
            for (int tx = rowMinX; tx <= rowMaxX; tx++)
            {
                int worldX = x0 + tx;
                float px = worldX + 0.5f;

                // The nearest point of the polyline, and how far along the stretch it lies (0..1).
                float bestSq = float.MaxValue;
                float along = 0f;
                for (int i = 0; i < pieces; i++)
                {
                    float ax = curveX[i];
                    float ay = curveY[i];
                    float dx = curveX[i + 1] - ax;
                    float dy = curveY[i + 1] - ay;
                    float t = Math.Clamp((((px - ax) * dx) + ((py - ay) * dy)) / MathF.Max((dx * dx) + (dy * dy), 1e-6f), 0f, 1f);
                    float ex = px - (ax + (t * dx));
                    float ey = py - (ay + (t * dy));
                    float sq = (ex * ex) + (ey * ey);
                    if (sq < bestSq)
                    {
                        bestSq = sq;
                        along = (i + t) / pieces;
                    }
                }

                if (bestSq >= reachSq)
                {
                    continue;
                }

                float dist = MathF.Sqrt(bestSq);
                float half = ha + ((hb - ha) * along);
                int index = row + tx;
                if (dist > half)
                {
                    Store(field, index, WorldConstants.RiverChannel + ((dist - half) / BankScale(half)));
                    continue;
                }

                float across = dist / half;
                Store(field, index, WorldConstants.RiverChannel * across);

                // A parabolic bed, as deep as the channel is wide (one tile less, for the tiles the edge rounds
                // off): zero at the banks, deepest mid-stream.
                float depth = WaterDepth.MaxDepthForChannelWidth((2f * half) - 1f) * (1f - (across * across));
                if (depth >= WaterDepth.MediumFrom &&
                    (SpatialHash.Hash32(seed, worldX >> 4, worldY >> 4, 0xF08DUL) & 7) == 0)
                {
                    // Natural fords break up big rivers into wadeable crossings every ~8 coarse zones.
                    depth = WaterDepth.MediumFrom * 0.9f;
                }

                StoreDepth(depthField, index, depth);
            }
        }
    }

    public static void StampLake(byte[] field, byte[] depthField, int x0, int y0, float lx, float ly, float radius)
    {
        float centreDepth = WaterDepth.MaxDepthForChannelWidth((2f * radius) - 1f);
        float reach = radius + MaxStampedDistance;
        int minX = Math.Max((int)MathF.Floor(lx - reach) - x0, 0);
        int maxX = Math.Min((int)MathF.Ceiling(lx + reach) - x0, RiverNetwork.RegionSize - 1);
        int minY = Math.Max((int)MathF.Floor(ly - reach) - y0, 0);
        int maxY = Math.Min((int)MathF.Ceiling(ly + reach) - y0, RiverNetwork.RegionSize - 1);
        for (int ty = minY; ty <= maxY; ty++)
        {
            float eyBase = y0 + ty + 0.5f - ly;
            int row = ty * RiverNetwork.RegionSize;
            for (int tx = minX; tx <= maxX; tx++)
            {
                float ex = x0 + tx + 0.5f - lx;
                float r = MathF.Sqrt((ex * ex) + (eyBase * eyBase));
                Store(field, row + tx, MathF.Max(r - radius, 0f));
                if (r < radius)
                {
                    float k = r / radius;
                    StoreDepth(depthField, row + tx, centreDepth * (1f - (k * k)));
                }
            }
        }
    }

    public static void StampLakeShores(
        SimplexNoise2D shoreWarp,
        byte[] field,
        byte[] depthField,
        int x0,
        int y0,
        int gx0,
        int gy0,
        int g,
        int cellCount,
        float[] filled,
        float[] relief,
        bool[] isLake)
    {
        const float Threshold = LakeDepth * 0.5f;

        float[] depth = ArrayPool<float>.Shared.Rent(cellCount);
        float[] smooth = ArrayPool<float>.Shared.Rent(cellCount);
        try
        {
            Array.Clear(depth, 0, cellCount);
            Array.Clear(smooth, 0, cellCount);

            int minCx = g;
            int minCy = g;
            int maxCx = -1;
            int maxCy = -1;
            for (int c = 0; c < cellCount; c++)
            {
                if (!isLake[c])
                {
                    continue;
                }

                // Every lake cell is at least LakeDepth deep, so the shore encloses the shallow rim as well.
                depth[c] = MathF.Max(filled[c] - relief[c], LakeDepth);
                minCx = Math.Min(minCx, c % g);
                maxCx = Math.Max(maxCx, c % g);
                minCy = Math.Min(minCy, c / g);
                maxCy = Math.Max(maxCy, c / g);
            }

            if (maxCx < 0)
            {
                return;
            }

            for (int cy = Math.Max(minCy - 2, 1); cy <= Math.Min(maxCy + 2, g - 2); cy++)
            {
                for (int cx = Math.Max(minCx - 2, 1); cx <= Math.Min(maxCx + 2, g - 2); cx++)
                {
                    float sum = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            float w = (dx == 0 ? 2f : 1f) * (dy == 0 ? 2f : 1f);
                            sum += depth[((cy + dy) * g) + cx + dx] * w;
                        }
                    }

                    smooth[(cy * g) + cx] = sum / 16f;
                }
            }

            // Reuse depth as "some lake within one cell": tiles far from any lake skip the warp noise.
            float[] near = depth;
            Array.Clear(near, 0, cellCount);
            for (int cy = Math.Max(minCy - 3, 1); cy <= Math.Min(maxCy + 3, g - 2); cy++)
            {
                for (int cx = Math.Max(minCx - 3, 1); cx <= Math.Min(maxCx + 3, g - 2); cx++)
                {
                    float m = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            m = MathF.Max(m, smooth[((cy + dy) * g) + cx + dx]);
                        }
                    }

                    near[(cy * g) + cx] = m;
                }
            }

            int tx0 = Math.Max(((gx0 + minCx - 3) * RiverNetwork.Cell) - x0, 0);
            int tx1 = Math.Min(((gx0 + maxCx + 4) * RiverNetwork.Cell) - x0, RiverNetwork.RegionSize - 1);
            int ty0 = Math.Max(((gy0 + minCy - 3) * RiverNetwork.Cell) - y0, 0);
            int ty1 = Math.Min(((gy0 + maxCy + 4) * RiverNetwork.Cell) - y0, RiverNetwork.RegionSize - 1);
            for (int ty = ty0; ty <= ty1; ty++)
            {
                float wy = y0 + ty + 0.5f;
                for (int tx = tx0; tx <= tx1; tx++)
                {
                    // The cell grid is coarse (16 tiles): warping the sample point with world-space noise bends
                    // shores that would otherwise follow straight cell rows and columns.
                    float wx = x0 + tx + 0.5f;
                    int ncx = (int)MathF.Floor(((wx - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - gx0);
                    int ncy = (int)MathF.Floor(((wy - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - gy0);
                    if (ncx < 0 || ncy < 0 || ncx >= g - 1 || ncy >= g - 1 ||
                        (near[(ncy * g) + ncx] <= 0f && near[(ncy * g) + ncx + 1] <= 0f &&
                         near[((ncy + 1) * g) + ncx] <= 0f && near[((ncy + 1) * g) + ncx + 1] <= 0f))
                    {
                        continue;
                    }

                    float warpX = shoreWarp.Evaluate(wx * ShoreWarpFrequency, wy * ShoreWarpFrequency) * ShoreWarpCells;
                    float warpY = shoreWarp.Evaluate((wx * ShoreWarpFrequency) + 71.3f, (wy * ShoreWarpFrequency) - 37.9f) * ShoreWarpCells;
                    float v = ((wy - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - gy0 + warpY;
                    int cy = (int)MathF.Floor(v);
                    float u = ((wx - (RiverNetwork.Cell * 0.5f)) / RiverNetwork.Cell) - gx0 + warpX;
                    int cx = (int)MathF.Floor(u);
                    if (cx < 0 || cx >= g - 1 || cy < 0 || cy >= g - 1)
                    {
                        continue;
                    }

                    float fy = v - cy;
                    float fx = u - cx;
                    float d00 = smooth[(cy * g) + cx];
                    float d10 = smooth[(cy * g) + cx + 1];
                    float d01 = smooth[((cy + 1) * g) + cx];
                    float d11 = smooth[((cy + 1) * g) + cx + 1];
                    if (d00 <= 0f && d10 <= 0f && d01 <= 0f && d11 <= 0f)
                    {
                        continue;
                    }

                    float top = d00 + ((d10 - d00) * fx);
                    float bottom = d01 + ((d11 - d01) * fx);
                    float d = top + ((bottom - top) * fy);
                    if (d >= Threshold)
                    {
                        // Lakes deepen with the depth of their basin, from the waterline to a deep heart.
                        Store(field, (ty * RiverNetwork.RegionSize) + tx, 0f);
                        float k = Math.Clamp((d - Threshold) / (MaxLakeDepth - Threshold), 0f, 1f);
                        StoreDepth(depthField, (ty * RiverNetwork.RegionSize) + tx, WaterDepth.MaxInlandDepth * k);
                        continue;
                    }

                    float gx = (d10 - d00 + ((d11 - d01 - (d10 - d00)) * fy)) / RiverNetwork.Cell;
                    float gy = (bottom - top) / RiverNetwork.Cell;
                    float grad = MathF.Max(MathF.Sqrt((gx * gx) + (gy * gy)), 1e-6f);
                    Store(field, (ty * RiverNetwork.RegionSize) + tx, 2.25f + ((Threshold - d) / grad));
                }
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(depth);
            ArrayPool<float>.Shared.Return(smooth);
        }
    }

    private static void Store(byte[] field, int index, float distance)
    {
        if (distance >= MaxStampedDistance)
        {
            return;
        }

        byte q = (byte)(distance * Quantum);
        if (q < field[index])
        {
            field[index] = q;
        }
    }

    private static void StoreDepth(byte[] depthField, int index, float depth)
    {
        byte q = (byte)(Math.Clamp(depth / WaterDepth.MaxInlandDepth, 0f, 1f) * 255f);
        if (q > depthField[index])
        {
            depthField[index] = q;
        }
    }
}
