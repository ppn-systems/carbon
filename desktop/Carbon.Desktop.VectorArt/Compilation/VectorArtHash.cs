// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>Deterministic pseudo-random hash helpers shared by vector prop compilation and rendering.</summary>
internal static class VectorArtHash
{
    /// <summary>Stable pseudo-random value in [0, 1] for a seed and an index.</summary>
    public static float Hash01(uint seed, int i)
    {
        uint h = seed ^ (uint)(i * 0x9E3779B9);
        h ^= h >> 16;
        h *= 0x7FEB352D;
        h ^= h >> 15;
        h *= 0x846CA68B;
        h ^= h >> 16;
        return (h & 0xFFFF) / 65535f;
    }
}
