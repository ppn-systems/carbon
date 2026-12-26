// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Replication;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Players;

/// <summary>Ends what belongs to a connection: open containers, replication and chunk streaming. Call under the world lock.</summary>
internal sealed class ConnectionRelease(
    FurnaceWatchers furnaces,
    ChestWindows chests,
    StorageWatchers storage,
    AoiReplicator replication,
    ChunkWorld2D chunkWorld)
{
    /// <summary>Releases one connection.</summary>
    public void ReleaseLocked(ulong connectionId)
    {
        furnaces.Remove(connectionId);
        chests.Remove(connectionId);
        storage.RemoveLocked(connectionId);
        replication.Untrack(connectionId);
        chunkWorld.ReleaseStream(connectionId);
    }
}
