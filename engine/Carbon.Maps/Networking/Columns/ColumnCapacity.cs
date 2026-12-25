// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Networking.Columns;

/// <summary>How far a column grows: in powers of two up to what the pool keeps, else exactly.</summary>
internal static class ColumnCapacity
{
    private const int Smallest = 16;

    public static int For(int needed) =>
        needed <= ChunkDeltaColumns.MaxRetainedCapacity
            ? Math.Min(ChunkDeltaColumns.MaxRetainedCapacity, Math.Max(Smallest, (int)BitOperations.RoundUpToPowerOf2((uint)needed)))
            : needed;
}
