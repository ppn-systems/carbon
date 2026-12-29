// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Data;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication;

/// <summary>
/// Which chunks a player may ask for (audit SA-10): those within <see cref="AuthoritativeWorld.ChunkRequestReach"/> of
/// the player's own chunk (Chebyshev distance). Call under the world lock.
/// </summary>
internal sealed class ChunkReach(PlayerRegistry players, WorldSimulation simulation, float tileSize)
{
    /// <summary>Gets whether the player of the connection may ask for the chunk; a connection with no body may not.</summary>
    public bool IsWithinLocked(ulong connectionId, int chunkX, int chunkY)
    {
        if (!players.TryGetByConnection(connectionId, out PlayerState? state) || !simulation.Entities.HasTransform(state.Entity))
        {
            return false;
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        int playerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / tileSize));
        int playerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / tileSize));
        return Math.Abs((long)chunkX - playerCx) <= AuthoritativeWorld.ChunkRequestReach &&
            Math.Abs((long)chunkY - playerCy) <= AuthoritativeWorld.ChunkRequestReach;
    }
}
