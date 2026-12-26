// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Testing;

/// <summary>Lays the ground a test stands on. A chunk keeps no ground of its own (ADR-133).</summary>
internal static class TestGround
{
    /// <summary>
    /// Writes a tile into its chunk, loading the chunk first. The tile lasts while the chunk stays resident: a world that
    /// leaves it and loads it again needs a generator that lays the tile itself. A client and a server each lay their own.
    /// </summary>
    public static void LayTile(this ChunkWorld2D world, int worldTileX, int worldTileY, in MapTile tile) =>
        world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(worldTileX), Chunk2D.ToChunkCoord(worldTileY))
            .SetTile(Chunk2D.ToLocalCoord(worldTileX), Chunk2D.ToLocalCoord(worldTileY), in tile);
}
