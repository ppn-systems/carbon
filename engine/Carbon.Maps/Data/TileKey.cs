// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Data;

/// <summary>A tile as one number, for keys of sets and maps: X in the high half, Y in the low half.</summary>
public static class TileKey
{
    /// <summary>Packs a tile.</summary>
    /// <param name="x">Tile X.</param>
    /// <param name="y">Tile Y.</param>
    public static long Pack(int x, int y) => ((long)x << 32) | (uint)y;

    /// <summary>Gets the tile of a key made by <see cref="Pack"/>.</summary>
    /// <param name="key">The key.</param>
    public static (int X, int Y) Unpack(long key) => ((int)(key >> 32), (int)(uint)key);
}
