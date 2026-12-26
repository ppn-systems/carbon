// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Construction;

// How many entries a book keeps in each chunk, so importing a chunk with none costs nothing.
internal sealed class ChunkTally
{
    private readonly Dictionary<(int X, int Y), int> _counts = new();

    public bool Holds(int chunkX, int chunkY) => _counts.ContainsKey((chunkX, chunkY));

    public void Count(int worldTileX, int worldTileY, int change)
    {
        (int X, int Y) chunk = (Chunk2D.ToChunkCoord(worldTileX), Chunk2D.ToChunkCoord(worldTileY));
        int count = _counts.GetValueOrDefault(chunk) + change;
        if (count == 0)
        {
            _ = _counts.Remove(chunk);
        }
        else
        {
            _counts[chunk] = count;
        }
    }
}
