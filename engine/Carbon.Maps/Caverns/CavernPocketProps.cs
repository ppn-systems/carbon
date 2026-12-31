// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Maps.Caverns;

/// <summary>
/// The props of a cavern pocket, sorted by the chunk of the pocket's window they stand in. Copying a chunk's allocates
/// nothing.
/// </summary>
internal sealed class CavernPocketProps
{
    private readonly int _minChunkX;
    private readonly int _minChunkY;
    private readonly int _chunkSpanX;
    private readonly int _chunkSpanY;
    private readonly int[] _chunkOffsets;
    private readonly MapProp[] _props;

    private CavernPocketProps(int minChunkX, int minChunkY, int chunkSpanX, int chunkSpanY, int[] chunkOffsets, MapProp[] props)
    {
        _minChunkX = minChunkX;
        _minChunkY = minChunkY;
        _chunkSpanX = chunkSpanX;
        _chunkSpanY = chunkSpanY;
        _chunkOffsets = chunkOffsets;
        _props = props;
    }

    /// <summary>Sorts the props furnished around <paramref name="site"/>, keeping their order within a chunk.</summary>
    public static CavernPocketProps Bucket(in CaveEntranceSite site, List<CavernPropEntry> rawProps)
    {
        int minChunkX = Chunk2D.ToChunkCoord(site.TileX - CavernPocketPlan.HalfExtent);
        int minChunkY = Chunk2D.ToChunkCoord(site.TileY - CavernPocketPlan.HalfExtent);
        int maxChunkX = Chunk2D.ToChunkCoord(site.TileX + CavernPocketPlan.HalfExtent - 1);
        int maxChunkY = Chunk2D.ToChunkCoord(site.TileY + CavernPocketPlan.HalfExtent - 1);
        int chunkSpanX = maxChunkX - minChunkX + 1;
        int chunkSpanY = maxChunkY - minChunkY + 1;
        int bucketCount = chunkSpanX * chunkSpanY;

        int[] chunkOffsets = new int[bucketCount + 1];
        for (int i = 0; i < rawProps.Count; i++)
        {
            CavernPropEntry entry = rawProps[i];
            int bx = entry.ChunkX - minChunkX;
            int by = entry.ChunkY - minChunkY;
            if ((uint)bx < (uint)chunkSpanX && (uint)by < (uint)chunkSpanY)
            {
                chunkOffsets[(by * chunkSpanX) + bx + 1]++;
            }
        }

        for (int i = 1; i <= bucketCount; i++)
        {
            chunkOffsets[i] += chunkOffsets[i - 1];
        }

        MapProp[] bucketedProps = new MapProp[chunkOffsets[bucketCount]];
        Span<int> writeCursors = bucketCount <= 64 ? stackalloc int[bucketCount] : new int[bucketCount];
        for (int i = 0; i < bucketCount; i++)
        {
            writeCursors[i] = chunkOffsets[i];
        }

        for (int i = 0; i < rawProps.Count; i++)
        {
            CavernPropEntry entry = rawProps[i];
            int bx = entry.ChunkX - minChunkX;
            int by = entry.ChunkY - minChunkY;
            if ((uint)bx < (uint)chunkSpanX && (uint)by < (uint)chunkSpanY)
            {
                int b = (by * chunkSpanX) + bx;
                bucketedProps[writeCursors[b]++] = entry.Prop;
            }
        }

        return new CavernPocketProps(minChunkX, minChunkY, chunkSpanX, chunkSpanY, chunkOffsets, bucketedProps);
    }

    /// <summary>Adds the props of the chunk at the given coordinates to <paramref name="chunk"/>.</summary>
    public void CopyTo(Chunk2D chunk, int chunkX, int chunkY)
    {
        int bx = chunkX - _minChunkX;
        int by = chunkY - _minChunkY;
        if ((uint)bx >= (uint)_chunkSpanX || (uint)by >= (uint)_chunkSpanY)
        {
            return;
        }

        int bucket = (by * _chunkSpanX) + bx;
        int start = _chunkOffsets[bucket];
        int end = _chunkOffsets[bucket + 1];
        for (int i = start; i < end; i++)
        {
            chunk.Props.Add(_props[i]);
        }
    }
}
