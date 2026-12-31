// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>How a duel ends for a player who cannot go on with it. Call under the world lock.</summary>
internal interface IDuelExits
{
    /// <summary>Cancels the player's duel.</summary>
    void CancelLocked(PlayerState state);

    /// <summary>Takes the connection out of its duel.</summary>
    void RemovePlayerLocked(ulong connectionId);
}
