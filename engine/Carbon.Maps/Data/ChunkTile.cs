// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Data;

/// <summary>A world tile as the chunks know it: the chunk that holds it and where it lies inside that chunk.</summary>
public readonly record struct ChunkTile(int ChunkX, int ChunkY, int LocalX, int LocalY)
{
    /// <summary>Gets the chunk and local tile of a world tile.</summary>
    public static ChunkTile Of(int tileX, int tileY) =>
        new(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY));
}
