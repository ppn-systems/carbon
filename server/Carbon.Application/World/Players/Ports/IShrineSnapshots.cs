// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a player sees of the shrines. Call under the world lock.</summary>
internal interface IShrineSnapshots
{
    /// <summary>Sends the player where their shrines stand.</summary>
    void SendSnapshotLocked(PlayerState state);
}
