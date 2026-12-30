// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Carbon.Maps.Data;

/// <summary>
/// The way between a position in the world and the grid: tile <c>n</c> covers <c>[n * size, (n + 1) * size)</c> on each
/// axis, west and north of the origin too, so a position on a border belongs to the tile that begins there.
/// </summary>
public static class TileSpace
{
    /// <summary>Gets the column or row of the tile a coordinate lies on.</summary>
    /// <param name="coordinate">X or Y of a position, in world units.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int TileOf(float coordinate, float tileSize) => (int)MathF.Floor(coordinate / tileSize);

    /// <summary>Gets the tile a position lies on.</summary>
    /// <param name="position">A position in world units.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int X, int Y) TileOf(Vector2 position, float tileSize) =>
        (TileOf(position.X, tileSize), TileOf(position.Y, tileSize));

    /// <summary>Gets the X or Y of the middle of a column or row of tiles.</summary>
    /// <param name="tile">Tile X or Y.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Middle(int tile, float tileSize) => (tile + 0.5f) * tileSize;

    /// <summary>Gets the position in the middle of a tile.</summary>
    /// <param name="tileX">Tile X.</param>
    /// <param name="tileY">Tile Y.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector2 Middle(int tileX, int tileY, float tileSize) => new(Middle(tileX, tileSize), Middle(tileY, tileSize));

    /// <summary>Gets the chunk a position lies in, in chunk coordinates.</summary>
    /// <param name="position">A position in world units.</param>
    /// <param name="tileSize">Tile size in world units.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (int X, int Y) ChunkOf(Vector2 position, float tileSize) =>
        (Chunk2D.ToChunkCoord(TileOf(position.X, tileSize)), Chunk2D.ToChunkCoord(TileOf(position.Y, tileSize)));
}
