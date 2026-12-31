// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The pickups a player asked for and that wait for the tick. Call under the world lock.</summary>
internal interface IQueuedPickups
{
    /// <summary>Takes the player's queued pickups.</summary>
    void StepLocked(PlayerState state);
}
