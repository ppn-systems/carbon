// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// Builds one region of water from the world seed and its relief: it rents the arrays of the routing grid, asks each step in
/// order and gives the arrays back. A region is a pure function of seed, relief and position, so it can be built on any
/// thread.
/// </summary>
internal sealed class RiverRegionBuilder
{
    private readonly ulong _seed;
    private readonly RoutingReliefBlocks _blocks;
    private readonly SpringFinder _springs;
    private readonly RiverChannelStamper _channels;
    private readonly LakeShoreStamper _shores;

    /// <summary>Initializes a new instance of the <see cref="RiverRegionBuilder"/> class.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="blocks">The relief the rivers are routed over.</param>
    public RiverRegionBuilder(ulong seed, RoutingReliefBlocks blocks)
    {
        _seed = seed;
        _blocks = blocks;
        _springs = new SpringFinder(seed);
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

            List<Spring> springs = _springs.Find(in grid, cells.Relief, x0, y0);
            List<int> inlandEnds = RiverTracer.Trace(in cells, springs);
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
