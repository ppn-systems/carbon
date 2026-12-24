// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Builds one region of water from the world seed and its relief: springs, rivers traced downhill, lakes and the stamping of
/// both onto tiles. A region is a pure function of seed, relief and position, so it can be built on any thread.
/// </summary>
internal sealed class RiverRegionBuilder
{
    private const int EstuaryCells = 3;

    // Polyline pieces per cell-to-cell stretch of river.
    private const int CurveSteps = 6;

    private const int FillApron = 384;

    // Any cell the priority flood raised (by at least one FillEpsilon) is under the basin's spill level.
    private const float FloodedDepth = RiverNetworkRouting.FillEpsilon * 0.5f;

    // How many cells of a lake basin's shallow rim join the lake.
    private const int LakeRimCells = 2;
    private const int MaxLakeRadiusCells = 24;

    private readonly ulong _seed;
    private readonly RoutingReliefBlocks _blocks;
    private readonly SimplexNoise2D _shoreWarp;

    /// <summary>Initializes a new instance of the <see cref="RiverRegionBuilder"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="blocks">The relief the rivers are routed over.</param>
    public RiverRegionBuilder(ulong seed, RoutingReliefBlocks blocks)
    {
        _seed = seed;
        _blocks = blocks;
        _shoreWarp = new SimplexNoise2D(seed ^ 0x6C8E9CF570932BD5UL);
    }

    /// <summary>Builds the water of the region at (<paramref name="rx"/>, <paramref name="ry"/>).</summary>
    /// <param name="rx">Region X.</param>
    /// <param name="ry">Region Y.</param>
    /// <param name="throwIfStopped">Called between the costly steps, so a build of a stopping world ends early.</param>
    /// <returns>The region.</returns>
    public RiverRegion Build(int rx, int ry, Action throwIfStopped)
    {
        int x0 = rx * RiverNetwork.RegionSize;
        int y0 = ry * RiverNetwork.RegionSize;

        int margin = RiverNetwork.MaxRiverLength + FillApron;
        int gx0 = DeterministicMath.FloorDiv(x0 - margin, RiverNetwork.Cell);
        int gy0 = DeterministicMath.FloorDiv(y0 - margin, RiverNetwork.Cell);
        int g = ((RiverNetwork.RegionSize + (2 * margin)) / RiverNetwork.Cell) + 1;
        int cellCount = g * g;

        float[] relief = ArrayPool<float>.Shared.Rent(cellCount);
        float[] filled = ArrayPool<float>.Shared.Rent(cellCount);
        bool[] done = ArrayPool<bool>.Shared.Rent(cellCount);
        int[] flow = ArrayPool<int>.Shared.Rent(cellCount);
        int[] next = ArrayPool<int>.Shared.Rent(cellCount);
        float[] mouth = ArrayPool<float>.Shared.Rent(cellCount);
        int[] prev = ArrayPool<int>.Shared.Rent(cellCount);
        bool[] isLake = ArrayPool<bool>.Shared.Rent(cellCount);

        try
        {
            _blocks.SampleGrid(gx0, gy0, g, relief);
            throwIfStopped();
            float[] coast = RiverNetworkRouting.BuildCoastDistance(
                relief,
                g,
                DeterministicMath.FloorDiv(x0, RiverNetwork.Cell) - gx0,
                DeterministicMath.FloorDiv(y0, RiverNetwork.Cell) - gy0);
            RiverNetworkRouting.Fill(relief, filled, done, g, cellCount);
            throwIfStopped();

            Array.Clear(flow, 0, cellCount);
            Array.Fill(next, -1, 0, cellCount);
            Array.Fill(mouth, 1f, 0, cellCount);
            Array.Fill(prev, -1, 0, cellCount);
            Array.Clear(isLake, 0, cellCount);

            List<(float Relief, int Cx, int Cy)> sources = new(128);
            List<int> lakeEnds = new(32);

            this.CollectSources(x0, y0, gx0, gy0, g, relief, sources);
            TraceRivers(sources, filled, flow, next, mouth, g, lakeEnds);

            byte[] field = new byte[RiverNetwork.RegionSize * RiverNetwork.RegionSize];
            byte[] depthField = new byte[RiverNetwork.RegionSize * RiverNetwork.RegionSize];
            Array.Fill(field, RiverRegion.FarAway);

            ComputeUpstreamLinks(flow, next, prev, cellCount);
            DetectAndExpandLakes(relief, filled, flow, isLake, g, cellCount);

            this.StampRiverStretches(field, depthField, x0, y0, gx0, gy0, g, cellCount, flow, next, prev, mouth, isLake);
            RiverNetworkStamper.StampLakeShores(_shoreWarp, field, depthField, x0, y0, gx0, gy0, g, cellCount, filled, relief, isLake);
            this.StampTerminalPools(field, depthField, x0, y0, gx0, gy0, g, flow, lakeEnds);

            return new RiverRegion(field, depthField, coast);
        }
        finally
        {
            ArrayPool<float>.Shared.Return(relief);
            ArrayPool<float>.Shared.Return(filled);
            ArrayPool<bool>.Shared.Return(done);
            ArrayPool<int>.Shared.Return(flow);
            ArrayPool<int>.Shared.Return(next);
            ArrayPool<float>.Shared.Return(mouth);
            ArrayPool<int>.Shared.Return(prev);
            ArrayPool<bool>.Shared.Return(isLake);
        }
    }

    private void CollectSources(
        int x0,
        int y0,
        int gx0,
        int gy0,
        int g,
        float[] relief,
        List<(float Relief, int Cx, int Cy)> sources)
    {
        int s0x = DeterministicMath.FloorDiv(x0 - RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s0y = DeterministicMath.FloorDiv(y0 - RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s1x = DeterministicMath.FloorDiv(x0 + RiverNetwork.RegionSize + RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s1y = DeterministicMath.FloorDiv(y0 + RiverNetwork.RegionSize + RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);

        for (int sy = s0y; sy <= s1y; sy++)
        {
            for (int sx = s0x; sx <= s1x; sx++)
            {
                ulong h = SpatialHash.Hash(_seed ^ 0x5D1C3A7B9E2F4061UL, sx, sy);
                if ((h & 0xFF) >= 136)
                {
                    continue; // ~53% of candidates yield springs
                }

                int px = (sx * RiverNetwork.SourceSpacing) + (int)((h >> 8) % RiverNetwork.SourceSpacing);
                int py = (sy * RiverNetwork.SourceSpacing) + (int)((h >> 24) % RiverNetwork.SourceSpacing);
                int cx = DeterministicMath.FloorDiv(px, RiverNetwork.Cell) - gx0;
                int cy = DeterministicMath.FloorDiv(py, RiverNetwork.Cell) - gy0;
                if (cx < 1 || cy < 1 || cx >= g - 1 || cy >= g - 1)
                {
                    continue;
                }

                float r = relief[(cy * g) + cx];
                if (r is >= RiverNetwork.MinSourceRelief and <= RiverNetwork.MaxSourceRelief)
                {
                    sources.Add((r, cx, cy));
                }
            }
        }

        sources.Sort((a, b) => b.Relief != a.Relief ? b.Relief.CompareTo(a.Relief) : (a.Cy != b.Cy ? a.Cy.CompareTo(b.Cy) : a.Cx.CompareTo(b.Cx)));
    }

    private static void TraceRivers(
        List<(float Relief, int Cx, int Cy)> sources,
        float[] filled,
        int[] flow,
        int[] next,
        float[] mouth,
        int g,
        List<int> lakeEnds)
    {
        HashSet<int> sourceCells = new(sources.Count);
        List<int> path = new(64);
        for (int si = 0; si < sources.Count; si++)
        {
            (_, int cx, int cy) = sources[si];
            int start = (cy * g) + cx;
            if (flow[start] > 0 || !sourceCells.Add(start))
            {
                continue;
            }

            path.Clear();
            RiverNetworkRouting.TracePureDownhill(filled, flow, g, cx, cy, path, out bool endsInLake);
            if (path.Count < 2)
            {
                continue;
            }

            for (int i = 0; i + 1 < path.Count; i++)
            {
                next[path[i]] = path[i + 1];
            }

            if (endsInLake)
            {
                lakeEnds.Add(path[^1]);
            }
            else if (filled[path[^1]] < RiverNetwork.SeaRelief)
            {
                for (int k = 0; k < Math.Min(EstuaryCells, path.Count); k++)
                {
                    int c = path[path.Count - 1 - k];
                    mouth[c] = MathF.Max(mouth[c], 1f + (0.45f * (EstuaryCells - k)));
                }
            }

            int guard = 0;
            for (int c = start; c >= 0 && guard < 4 * g; c = next[c], guard++)
            {
                flow[c]++;
            }
        }
    }

    private static void ComputeUpstreamLinks(int[] flow, int[] next, int[] prev, int cellCount)
    {
        for (int c = 0; c < cellCount; c++)
        {
            int n = next[c];
            if (n >= 0 && (prev[n] < 0 || flow[c] > flow[prev[n]] || (flow[c] == flow[prev[n]] && c < prev[n])))
            {
                prev[n] = c;
            }
        }
    }

    private static void DetectAndExpandLakes(float[] relief, float[] filled, int[] flow, bool[] isLake, int g, int cellCount)
    {
        // Bounded depression lakes along river courses (prevents cross-region infinite flood-fill seams).
        Stack<int> pending = new();
        for (int c = 0; c < cellCount; c++)
        {
            float d0 = filled[c] - relief[c];
            if (flow[c] == 0 || isLake[c] || d0 < RiverNetworkStamper.LakeDepth || d0 > RiverNetworkStamper.MaxLakeDepth)
            {
                continue;
            }

            int originX = c % g;
            int originY = c / g;
            isLake[c] = true;
            pending.Push(c);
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

                    if (Math.Max(Math.Abs(nx - originX), Math.Abs(ny - originY)) > MaxLakeRadiusCells)
                    {
                        continue;
                    }

                    int n = (ny * g) + nx;
                    float dn = filled[n] - relief[n];
                    if (!isLake[n] && dn >= RiverNetworkStamper.LakeDepth && dn <= RiverNetworkStamper.MaxLakeDepth)
                    {
                        isLake[n] = true;
                        pending.Push(n);
                    }
                }
            }
        }

        // The shallow rim of a lake basin (flooded, but shallower than LakeDepth) joins the lake for a couple
        // of cells. Rivers crossing a filled flat follow the fill's epsilon gradient in rigid straight D8 lines;
        // on a rim left dry they showed as long ruler-straight channels running beside the lake shore.
        List<int> rim = new(64);
        for (int pass = 0; pass < LakeRimCells; pass++)
        {
            rim.Clear();
            for (int c = 0; c < cellCount; c++)
            {
                float dc = filled[c] - relief[c];
                if (isLake[c] || dc < FloodedDepth || dc > RiverNetworkStamper.MaxLakeDepth)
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

    private void StampRiverStretches(
        byte[] field,
        byte[] depthField,
        int x0,
        int y0,
        int gx0,
        int gy0,
        int g,
        int cellCount,
        int[] flow,
        int[] next,
        int[] prev,
        float[] mouth,
        bool[] isLake)
    {
        Span<float> curveX = stackalloc float[CurveSteps + 1];
        Span<float> curveY = stackalloc float[CurveSteps + 1];

        // Only stretches starting within this many cells of the region can reach into it (a stretch spans
        // at most two cells, plus its widest reach); most of the routing grid lies outside the region.
        const int StampCells = 2 + (int)((RiverNetworkStamper.MaxHalfWidth + ((RiverNetworkStamper.MaxStampedDistance - WorldConstants.RiverChannel) * RiverNetworkStamper.MaxBankScale)) / RiverNetwork.Cell) + 1;
        int regionCx = DeterministicMath.FloorDiv(x0, RiverNetwork.Cell) - gx0;
        int regionCy = DeterministicMath.FloorDiv(y0, RiverNetwork.Cell) - gy0;
        for (int a = 0; a < cellCount; a++)
        {
            int b = next[a];
            if (b < 0 || (isLake[a] && isLake[b]))
            {
                continue; // no channel inside a lake: the lake surface covers it
            }

            int acx = a % g;
            int acy = a / g;
            if (acx < regionCx - StampCells || acx > regionCx + (RiverNetwork.RegionSize / RiverNetwork.Cell) + StampCells ||
                acy < regionCy - StampCells || acy > regionCy + (RiverNetwork.RegionSize / RiverNetwork.Cell) + StampCells)
            {
                continue;
            }

            int p0 = prev[a] >= 0 ? prev[a] : a;
            int p3 = next[b] >= 0 ? next[b] : b;
            (float x0p, float y0p) = RiverNetworkStamper.CellPoint(_seed, p0, g, gx0, gy0);
            (float ax, float ay) = RiverNetworkStamper.CellPoint(_seed, a, g, gx0, gy0);
            (float bx, float by) = RiverNetworkStamper.CellPoint(_seed, b, g, gx0, gy0);
            (float x3p, float y3p) = RiverNetworkStamper.CellPoint(_seed, p3, g, gx0, gy0);
            float ha = prev[a] < 0
                ? RiverNetworkStamper.HeadwaterHalfWidth
                : RiverNetworkStamper.HalfWidth(flow[a], mouth[a]);
            float hb = RiverNetworkStamper.HalfWidth(flow[b], mouth[b]);

            for (int i = 0; i <= CurveSteps; i++)
            {
                float t = i / (float)CurveSteps;
                curveX[i] = RiverNetworkStamper.CatmullRom(x0p, ax, bx, x3p, t);
                curveY[i] = RiverNetworkStamper.CatmullRom(y0p, ay, by, y3p, t);
            }

            RiverNetworkStamper.StampCurve(_seed, field, depthField, x0, y0, curveX, curveY, ha, hb);
        }
    }

    private void StampTerminalPools(
        byte[] field,
        byte[] depthField,
        int x0,
        int y0,
        int gx0,
        int gy0,
        int g,
        int[] flow,
        List<int> lakeEnds)
    {
        for (int i = 0; i < lakeEnds.Count; i++)
        {
            int end = lakeEnds[i];
            (float lx, float ly) = RiverNetworkStamper.CellPoint(_seed, end, g, gx0, gy0);
            // A pool clearly wider than the river that fills it.
            RiverNetworkStamper.StampLake(
                field,
                depthField,
                x0,
                y0,
                lx,
                ly,
                Math.Clamp(1.5f * RiverNetworkStamper.HalfWidth(flow[end], 1f), RiverNetworkStamper.MinPoolRadius, RiverNetworkStamper.MaxHalfWidth));
        }
    }
}
