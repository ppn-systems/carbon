// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>Which picture a tile of the caverns shows.</summary>
public static class CavernTileVariant
{
    private const ulong Salt = 0xCA7E41UL;

    /// <summary>Gets the picture of a tile; the same world and tile always give the same one.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    public static byte Of(ulong seed, int worldTileX, int worldTileY) =>
        (byte)(SpatialHash.Hash32(seed, worldTileX, worldTileY, Salt) & 0xFFU);
}
