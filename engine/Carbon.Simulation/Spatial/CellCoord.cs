// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Spatial;

/// <summary>
/// Represents discrete 2D integer cell coordinates in a spatial hash grid.
/// </summary>
/// <param name="X">Horizontal cell index.</param>
/// <param name="Y">Vertical cell index.</param>
public readonly record struct CellCoord(int X, int Y)
{
    /// <summary>
    /// Computes a 64-bit spatial hash key uniquely representing this coordinate pair.
    /// </summary>
    public ulong Key => ((ulong)(uint)this.X << 32) | (uint)this.Y;

    // The key of the grid's dictionaries, not Key: the default hash of a ulong is the XOR of its halves, which puts every cell of a
    // diagonal in one bucket (40,000 cells around the origin share 256 hash codes). An odd multiplier is a bijection, so distinct
    // cells keep distinct keys while their hash codes spread out.
    internal ulong HashKey => this.Key * 0x9E3779B97F4A7C15UL;
}
