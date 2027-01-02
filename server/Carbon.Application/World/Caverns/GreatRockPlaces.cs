// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Props;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>Where the great rocks lie in the world, and whether anyone is there to see what comes out of one.</summary>
internal sealed class GreatRockPlaces(ChunkWorld2D chunkWorld, TilePresence presence)
{
    private const int NearTiles = 24;

    /// <summary>Gets the middle of a tile.</summary>
    public Vector2 Middle(int tileX, int tileY) => TileSpace.Middle(tileX, tileY, chunkWorld.TileSize);

    /// <summary>Whether the tile's chunk is still loaded and a living player is near it.</summary>
    public bool IsWatched(int tileX, int tileY) =>
        chunkWorld.Chunks.TryGet(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out _) &&
        presence.IsNear(tileX, tileY, NearTiles);
}
