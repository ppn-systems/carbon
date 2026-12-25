// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Builds one region of water from the world seed and its relief: it rents the arrays of the routing grid, asks each step in
/// order and gives the arrays back. A region is a pure function of seed, relief and position, so it can be built on any
/// thread.
/// </summary>
internal sealed class RiverRegionBuilder
{
    private const int EstuaryCells = 3;

    private readonly ulong _seed;
    private readonly RoutingReliefBlocks _blocks;
    private readonly RiverChannelStamper _channels;
    private readonly LakeShoreStamper _shores;

    /// <summary>Initializes a new instance of the <see cref="RiverRegionBuilder"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="blocks">The relief the rivers are routed over.</param>
    public RiverRegionBuilder(ulong seed, RoutingReliefBlocks blocks)
    {
        _seed = seed;
        _blocks = blocks;
        _channels = new RiverChannelStamper(seed);
        _shores = new LakeShoreStamper(seed);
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
        RoutingGrid grid = RoutingGrid.ForRegion(_seed, x0, y0);
        int cellCount = grid.CellCount;
        RoutingCells cells = new(
            grid,
            ArrayPool<float>.Shared.Rent(cellCount),
            ArrayPool<float>.Shared.Rent(cellCount),
            ArrayPool<bool>.Shared.Rent(cellCount),
            ArrayPool<int>.Shared.Rent(cellCount),
            ArrayPool<int>.Shared.Rent(cellCount),
            ArrayPool<int>.Shared.Rent(cellCount),
            ArrayPool<float>.Shared.Rent(cellCount),
            ArrayPool<bool>.Shared.Rent(cellCount));

        try
        {
            _blocks.SampleGrid(grid.OriginX, grid.OriginY, grid.Side, cells.Relief);
            throwIfStopped();
            float[] coast = RiverNetworkRouting.BuildCoastDistance(
                cells.Relief,
                grid.Side,
                DeterministicMath.FloorDiv(x0, RiverNetwork.Cell) - grid.OriginX,
                DeterministicMath.FloorDiv(y0, RiverNetwork.Cell) - grid.OriginY);
            RiverNetworkRouting.Fill(cells.Relief, cells.Filled, cells.Done, grid.Side, cellCount);
            throwIfStopped();

            Array.Clear(cells.Flow, 0, cellCount);
            Array.Fill(cells.Next, -1, 0, cellCount);
            Array.Fill(cells.Mouth, 1f, 0, cellCount);
            Array.Fill(cells.Prev, -1, 0, cellCount);

            List<(float Relief, int Cx, int Cy)> sources = new(128);
            List<int> inlandEnds = new(32);
            this.CollectSources(x0, y0, grid.OriginX, grid.OriginY, grid.Side, cells.Relief, sources);
            TraceRivers(sources, cells.Filled, cells.Flow, cells.Next, cells.Mouth, grid.Side, inlandEnds);
            ComputeUpstreamLinks(cells.Flow, cells.Next, cells.Prev, cellCount);
            LakeFinder.Find(in cells);

            WaterField field = WaterField.CreateDry(x0, y0);
            _channels.Stamp(in field, in cells);
            _shores.Stamp(in field, in cells);
            RoundPoolStamper.StampRiverEnds(in field, in cells, inlandEnds);

            return new RiverRegion(field.Distances, field.Depths, coast);
        }
        finally
        {
            Return(in cells);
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

    private static void Return(in RoutingCells cells)
    {
        ArrayPool<float>.Shared.Return(cells.Relief);
        ArrayPool<float>.Shared.Return(cells.Filled);
        ArrayPool<bool>.Shared.Return(cells.Done);
        ArrayPool<int>.Shared.Return(cells.Flow);
        ArrayPool<int>.Shared.Return(cells.Next);
        ArrayPool<int>.Shared.Return(cells.Prev);
        ArrayPool<float>.Shared.Return(cells.Mouth);
        ArrayPool<bool>.Shared.Return(cells.IsLake);
    }
}
