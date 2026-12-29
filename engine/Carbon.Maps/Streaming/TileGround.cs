// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Maps.Streaming;

/// <summary>The ground of a world, tile by tile: that of the loaded chunk, or else what the seed makes. Loads nothing.</summary>
public sealed class TileGround
{
    private readonly ChunkStreamer _chunks;
    private readonly IWorldGenerator _generator;
    private readonly float _frequency;

    internal TileGround(ChunkStreamer chunks, IWorldGenerator generator, float frequency, float tileSize)
    {
        _chunks = chunks;
        _generator = generator;
        _frequency = frequency;
        this.TileSize = tileSize;
    }

    /// <summary>Gets the world units one tile spans.</summary>
    public float TileSize { get; }

    /// <summary>Gets the tile the seed makes at the world coordinate, whatever is loaded. Safe on any thread.</summary>
    public MapTile SampleTile(int worldTileX, int worldTileY) => _generator.SampleTile(worldTileX, worldTileY, _frequency);

    /// <summary>
    /// Gets the tile at the world coordinate without loading its chunk: the loaded chunk if there is one, otherwise the
    /// generator's sample. Player edits to unloaded chunks are not reflected.
    /// </summary>
    public MapTile PeekTile(int worldTileX, int worldTileY)
    {
        (int cx, int cy, int lx, int ly) = ChunkTile.Of(worldTileX, worldTileY);
        if (_chunks.TryGet(cx, cy, out Chunk2D? chunk) && chunk is not null)
        {
            return chunk.GetTile(lx, ly);
        }

        return this.SampleTile(worldTileX, worldTileY);
    }
}
