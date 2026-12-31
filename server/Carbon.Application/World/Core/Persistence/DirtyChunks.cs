// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Core.Persistence;

/// <summary>The chunks of a world changed since a save last took them. Read and written under the world lock.</summary>
internal sealed class DirtyChunks
{
    /// <summary>Gets the packed keys of the changed chunks; the save empties the set when it takes them.</summary>
    public HashSet<long> Keys { get; } = [];

    /// <summary>Marks the chunk that holds a tile.</summary>
    public void MarkTileDirty(int tileX, int tileY) =>
        _ = this.Keys.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
}
