// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.Storage;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Players;

/// <summary>
/// Ends what belongs to a connection: the work of its builder, open containers, replication and chunk streaming. Call under
/// the world lock.
/// </summary>
internal sealed class ConnectionRelease(
    BuildOrders building,
    FurnaceWatchers furnaces,
    ChestWindows chests,
    StorageWatchers storage,
    AoiReplicator replication,
    ChunkWorld2D chunkWorld)
{
    /// <summary>Releases <paramref name="connectionId"/>, which <paramref name="state"/> played on.</summary>
    public void ReleaseLocked(PlayerState state, ulong connectionId)
    {
        building.End(state.Build);
        furnaces.Remove(connectionId);
        chests.Remove(connectionId);
        storage.RemoveLocked(connectionId);
        replication.Untrack(connectionId);
        chunkWorld.ReleaseStream(connectionId);
    }
}
