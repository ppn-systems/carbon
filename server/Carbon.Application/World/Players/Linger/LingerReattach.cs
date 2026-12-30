// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Ports;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Linger;

/// <summary>Puts a lingering player back under a connection, with the ground around them streamed to it. Under the lock.</summary>
internal sealed class LingerReattach(
    LingerService linger,
    ChunkWorld2D chunkWorld,
    IWorldViews replication,
    WorldSimulation simulation)
{
    /// <summary>Rebinds the player and answers where they stand.</summary>
    public Vector2 ReattachLocked(PlayerState state, ulong connectionId)
    {
        chunkWorld.ReleaseStream(state.Session.ConnectionId);
        linger.ResumeLocked(state, connectionId);
        replication.Track(connectionId);

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        chunkWorld.UpdateAroundPosition(position, chunkRadius: WorldDefaults.StreamChunkRadius, evictionRadius: 8, stream: connectionId);
        return position;
    }
}
