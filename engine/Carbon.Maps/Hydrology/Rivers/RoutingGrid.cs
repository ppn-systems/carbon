// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>
/// The square of coarse cells one region's rivers are routed over: where it starts, how many cells it has and the point of
/// each cell a river passes through.
/// </summary>
internal readonly struct RoutingGrid
{
    // Cells beyond the longest river, so the priority flood sees the basins round the region.
    private const int FillApron = 384;

    private readonly ulong _seed;

    private RoutingGrid(ulong seed, int originX, int originY, int side)
    {
        _seed = seed;
        this.OriginX = originX;
        this.OriginY = originY;
        this.Side = side;
    }

    /// <summary>Gets the cell X, in world cells, of the first column.</summary>
    public int OriginX { get; }

    /// <summary>Gets the cell Y, in world cells, of the first row.</summary>
    public int OriginY { get; }

    public int Side { get; }

    public int CellCount => this.Side * this.Side;

    /// <summary>Gets the grid of the region whose first tile is (<paramref name="x0"/>, <paramref name="y0"/>).</summary>
    public static RoutingGrid ForRegion(ulong seed, int x0, int y0)
    {
        int margin = RiverNetwork.MaxRiverLength + FillApron;
        return new RoutingGrid(
            seed,
            DeterministicMath.FloorDiv(x0 - margin, RiverNetwork.Cell),
            DeterministicMath.FloorDiv(y0 - margin, RiverNetwork.Cell),
            ((RiverNetwork.RegionSize + (2 * margin)) / RiverNetwork.Cell) + 1);
    }

    /// <summary>Gets the world tile point of a cell: its centre, jittered by the seed.</summary>
    public (float X, float Y) PointOf(int index)
    {
        int cx = this.OriginX + (index % this.Side);
        int cy = this.OriginY + (index / this.Side);
        ulong h = SpatialHash.Hash(_seed ^ 0x2B7E151628AED2A6UL, cx, cy);
        float jx = (((h & 0xFFFF) / 65535f) - 0.5f) * (RiverNetwork.Cell * 0.45f);
        float jy = ((((h >> 16) & 0xFFFF) / 65535f) - 0.5f) * (RiverNetwork.Cell * 0.45f);
        return ((cx * RiverNetwork.Cell) + (RiverNetwork.Cell * 0.5f) + jx, (cy * RiverNetwork.Cell) + (RiverNetwork.Cell * 0.5f) + jy);
    }
}
