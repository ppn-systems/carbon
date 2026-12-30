// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a player is told of their own status effects. Call under the world lock.</summary>
internal interface IOwnerStatusSync
{
    /// <summary>Queues the effects the player's client should show.</summary>
    void QueueStatusEffectSyncLocked(PlayerState state);
}
