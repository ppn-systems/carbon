// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Coarse D8 priority-flood depression filling, steepest-descent river tracing, and chamfer coast distance.
/// </summary>
internal static class RiverNetworkRouting
{
    public const float FillEpsilon = 1e-5f;

    private const int CoastApronCells = 16;

    public static readonly ImmutableArray<(int Dx, int Dy, float Len)> D8 =
    [
        (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f),
        (1, 1, 1.4142135f), (1, -1, 1.4142135f), (-1, 1, 1.4142135f), (-1, -1, 1.4142135f),
    ];

    public static int FloorDiv(int a, int b) => a >= 0 ? a / b : ((a + 1) / b) - 1;

    public static void Fill(float[] relief, float[] filled, bool[] done, int g, int cellCount)
    {
        Array.Clear(done, 0, cellCount);
        PriorityQueue<int, float> open = new(cellCount / 8);

        for (int c = 0; c < cellCount; c++)
        {
            int cx = c % g;
            int cy = c / g;
            if (cx == 0 || cy == 0 || cx == g - 1 || cy == g - 1 || relief[c] < RiverNetwork.SeaRelief)
            {
                filled[c] = relief[c];
                done[c] = true;
            }
        }

        for (int c = 0; c < cellCount; c++)
        {
            if (done[c] && TouchesLand(done, c, g))
            {
                open.Enqueue(c, relief[c]);
            }
        }

        while (open.TryDequeue(out int c, out float level))
        {
            int cx = c % g;
            int cy = c / g;
            for (int i = 0; i < D8.Length; i++)
            {
                int nx = cx + D8[i].Dx;
                int ny = cy + D8[i].Dy;
                if (nx < 0 || ny < 0 || nx >= g || ny >= g)
                {
                    continue;
                }

                int n = (ny * g) + nx;
                if (done[n])
                {
                    continue;
                }

                done[n] = true;
                filled[n] = MathF.Max(relief[n], level + FillEpsilon);
                open.Enqueue(n, filled[n]);
            }
        }
    }

    // Pure steepest descent on filled elevation guarantees identical routing paths regardless of which upstream
    // sources exist in a neighboring region's window.
    public static void TracePureDownhill(
        float[] filled,
        int[] flow,
        int g,
        int cx,
        int cy,
        List<int> path,
        out bool endsInLake)
    {
        path.Add((cy * g) + cx);
        endsInLake = false;
        int maxSteps = RiverNetwork.MaxRiverLength / RiverNetwork.Cell;

        for (int step = 0; step < maxSteps; step++)
        {
            float here = filled[(cy * g) + cx];
            if (here < RiverNetwork.SeaRelief)
            {
                return;
            }

            int bestX = -1;
            int bestY = -1;
            float bestSlope = 0f;
            for (int i = 0; i < D8.Length; i++)
            {
                int nx = cx + D8[i].Dx;
                int ny = cy + D8[i].Dy;
                if (nx < 0 || ny < 0 || nx >= g || ny >= g)
                {
                    continue;
                }

                float nr = filled[(ny * g) + nx];
                if (nr >= here)
                {
                    continue;
                }

                float slope = (here - nr) / D8[i].Len;
                if (slope > bestSlope)
                {
                    bestSlope = slope;
                    bestX = nx;
                    bestY = ny;
                }
            }

            if (bestX < 0)
            {
                // Nowhere lower to go (the edge of the routing window): pool here rather than stop dead on land.
                endsInLake = true;
                return;
            }

            cx = bestX;
            cy = bestY;
            int idx = (cy * g) + cx;
            path.Add(idx);

            if (flow[idx] > 0)
            {
                return;
            }
        }

        endsInLake = true;
    }

    // Chamfer distance (in tiles) from every cell around the region to the nearest land cell, capped at the apron:
    // the sea gets deeper the farther it is from any coast. The window holds every cell within the cap of the
    // region, so neighbouring regions agree on the cells they share and the sea floor has no seams.
    public static float[] BuildCoastDistance(float[] relief, int g, int regionCx, int regionCy)
    {
        const int Window = RiverNetwork.CoastCellsPerSide + (2 * CoastApronCells);
        const float Cap = CoastApronCells * RiverNetwork.Cell;
        const float Straight = RiverNetwork.Cell;
        const float Diagonal = RiverNetwork.Cell * 1.4142135f;

        float[] dist = ArrayPool<float>.Shared.Rent(Window * Window);
        try
        {
            int wx0 = regionCx - 1 - CoastApronCells;
            int wy0 = regionCy - 1 - CoastApronCells;
            for (int y = 0; y < Window; y++)
            {
                for (int x = 0; x < Window; x++)
                {
                    int gx = Math.Clamp(wx0 + x, 0, g - 1);
                    int gy = Math.Clamp(wy0 + y, 0, g - 1);
                    dist[(y * Window) + x] = relief[(gy * g) + gx] >= RiverNetwork.SeaRelief ? 0f : Cap;
                }
            }

            for (int y = 0; y < Window; y++)
            {
                for (int x = 0; x < Window; x++)
                {
                    int i = (y * Window) + x;
                    float d = dist[i];
                    if (x > 0) { d = MathF.Min(d, dist[i - 1] + Straight); }
                    if (y > 0)
                    {
                        d = MathF.Min(d, dist[i - Window] + Straight);
                        if (x > 0) { d = MathF.Min(d, dist[i - Window - 1] + Diagonal); }
                        if (x < Window - 1) { d = MathF.Min(d, dist[i - Window + 1] + Diagonal); }
                    }

                    dist[i] = d;
                }
            }

            for (int y = Window - 1; y >= 0; y--)
            {
                for (int x = Window - 1; x >= 0; x--)
                {
                    int i = (y * Window) + x;
                    float d = dist[i];
                    if (x < Window - 1) { d = MathF.Min(d, dist[i + 1] + Straight); }
                    if (y < Window - 1)
                    {
                        d = MathF.Min(d, dist[i + Window] + Straight);
                        if (x < Window - 1) { d = MathF.Min(d, dist[i + Window + 1] + Diagonal); }
                        if (x > 0) { d = MathF.Min(d, dist[i + Window - 1] + Diagonal); }
                    }

                    dist[i] = d;
                }
            }

            float[] coast = new float[RiverNetwork.CoastCellsPerSide * RiverNetwork.CoastCellsPerSide];
            for (int y = 0; y < RiverNetwork.CoastCellsPerSide; y++)
            {
                Array.Copy(dist, ((y + CoastApronCells) * Window) + CoastApronCells, coast, y * RiverNetwork.CoastCellsPerSide, RiverNetwork.CoastCellsPerSide);
            }

            return coast;
        }
        finally
        {
            ArrayPool<float>.Shared.Return(dist);
        }
    }

    private static bool TouchesLand(bool[] done, int c, int g)
    {
        int cx = c % g;
        int cy = c / g;
        for (int i = 0; i < D8.Length; i++)
        {
            int nx = cx + D8[i].Dx;
            int ny = cy + D8[i].Dy;
            if (nx >= 0 && ny >= 0 && nx < g && ny < g && !done[(ny * g) + nx])
            {
                return true;
            }
        }

        return false;
    }
}
