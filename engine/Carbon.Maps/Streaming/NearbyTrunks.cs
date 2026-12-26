// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Walks the solid trunks of the loaded chunks near an area, chunk by chunk and row by row. A trunk reaches out of the
/// chunk that holds it, so the area is widened by <see cref="Margin"/> to find the chunks.
/// </summary>
internal ref struct NearbyTrunks
{
    /// <summary>How far beyond an area a trunk can stand and still reach into it.</summary>
    public const float Margin = 48f;

    private readonly ChunkStreamer _chunks;
    private readonly int _minChunkX;
    private readonly int _maxChunkX;
    private readonly int _maxChunkY;
    private int _chunkX;
    private int _chunkY;

    /// <summary>Starts a walk over the chunks under the area from <paramref name="min"/> to <paramref name="max"/>.</summary>
    public NearbyTrunks(ChunkStreamer chunks, float tileSize, Vector2 min, Vector2 max)
    {
        float chunkSizeWorld = Chunk2D.Size * tileSize;
        _chunks = chunks;
        _minChunkX = (int)MathF.Floor(min.X / chunkSizeWorld);
        _maxChunkX = (int)MathF.Floor(max.X / chunkSizeWorld);
        _maxChunkY = (int)MathF.Floor(max.Y / chunkSizeWorld);
        _chunkX = _minChunkX;
        _chunkY = (int)MathF.Floor(min.Y / chunkSizeWorld);
    }

    /// <summary>Gets the trunks of the next loaded chunk.</summary>
    public bool TryNext(out ReadOnlySpan<PropCircle> trunks)
    {
        while (_chunkY <= _maxChunkY && _minChunkX <= _maxChunkX)
        {
            int cx = _chunkX;
            int cy = _chunkY;
            if (_chunkX == _maxChunkX)
            {
                _chunkX = _minChunkX;
                _chunkY++;
            }
            else
            {
                _chunkX++;
            }

            if (_chunks.TryGet(cx, cy, out Chunk2D? chunk) && chunk is not null)
            {
                trunks = chunk.Props.SolidCircles;
                return true;
            }
        }

        trunks = default;
        return false;
    }
}
