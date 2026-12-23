// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Hashes packed chunk coordinates (<see cref="Data.Chunk2D.PackKey"/>). The default hash of a long is the XOR of its
/// halves, which puts every chunk of a diagonal in one bucket, and every tile read looks a chunk up.
/// </summary>
internal sealed class ChunkKeyComparer : IEqualityComparer<long>
{
    public static readonly ChunkKeyComparer Instance = new();

    public bool Equals(long x, long y) => x == y;

    public int GetHashCode(long obj) => (int)(((ulong)obj * 0x9E3779B97F4A7C15UL) >> 32);
}
