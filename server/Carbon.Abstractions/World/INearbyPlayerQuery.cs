// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;

namespace Carbon.Abstractions.World;

/// <summary>Finds the players near a player (Nearby chat, ADR-058), read on the world tick so it never races the simulation.</summary>
public interface INearbyPlayerQuery
{
    /// <summary>
    /// Queues a lookup that the next world tick answers: the connections of every player in the same zone within
    /// <paramref name="radius"/> world units of the player, the player included.
    /// </summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="radius">Radius in world units.</param>
    /// <param name="output">Receives the connections; filled on the tick thread before the task completes.</param>
    /// <returns><see langword="false"/> when the player is not in a world (or the world shut down).</returns>
    ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output);
}
