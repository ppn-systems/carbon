// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The player's air, as their own report sends it. Call under the world lock.</summary>
internal interface IAirSync
{
    /// <summary>Queues the air the player's client should show.</summary>
    void QueueSync(PlayerState state);
}
