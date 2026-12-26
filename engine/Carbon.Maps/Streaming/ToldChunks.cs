// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The chunks of a replica that the authority has told of. A chunk a replica only generated holds what the seed makes of
/// it, so an empty tile there does not say that nothing stands on it.
/// </summary>
public sealed class ToldChunks
{
    private readonly Lock _gate = new();
    private readonly HashSet<long> _told = [];

    /// <summary>
    /// Notes that the authority has told what players changed in a chunk, nothing included. A replica's world calls it
    /// after it has imported what was told.
    /// </summary>
    public void Note(int chunkX, int chunkY)
    {
        lock (_gate)
        {
            _ = _told.Add(Chunk2D.PackKey(chunkX, chunkY));
        }
    }

    /// <summary>Gets whether <see cref="Note"/> was told of a chunk.</summary>
    public bool Has(int chunkX, int chunkY)
    {
        lock (_gate)
        {
            return _told.Contains(Chunk2D.PackKey(chunkX, chunkY));
        }
    }
}
