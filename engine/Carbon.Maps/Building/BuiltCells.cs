// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;

namespace Carbon.Maps.Building;

/// <summary>
/// Says of a layout cell that nothing was ever built there, with one read. One bit stands for every cell 256 cells apart,
/// so the other answer is only "perhaps". Safe to use from any thread.
/// </summary>
internal sealed class BuiltCells
{
    private const int SideBits = 8;
    private const int SideMask = (1 << SideBits) - 1;

    private readonly ulong[] _bits = new ulong[1 << ((2 * SideBits) - 6)];

    /// <summary>Gets whether something may have been built in the cell; <c>false</c> is certain.</summary>
    public bool MayHold(int cellX, int cellY)
    {
        int bit = BitOf(cellX, cellY);
        return (Volatile.Read(ref _bits[bit >> 6]) & (1UL << (bit & 63))) != 0UL;
    }

    /// <summary>Records that something is built in the cell.</summary>
    public void Note(int cellX, int cellY)
    {
        if (!this.MayHold(cellX, cellY))
        {
            int bit = BitOf(cellX, cellY);
            _ = Interlocked.Or(ref _bits[bit >> 6], 1UL << (bit & 63));
        }
    }

    private static int BitOf(int cellX, int cellY) => ((cellY & SideMask) << SideBits) | (cellX & SideMask);
}
