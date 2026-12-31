// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The hunts a welcomed player is still waiting for.</summary>
internal interface IHuntHydration
{
    /// <summary>Starts reading the player's hunt.</summary>
    void StartLoad(ulong connectionId, PlayerState state);
}
