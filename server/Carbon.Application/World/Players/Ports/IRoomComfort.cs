// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The comfort of the room a player is in. Call under the world lock.</summary>
internal interface IRoomComfort
{
    /// <summary>Gives the player what their room gives.</summary>
    void ApplyRoomComfortLocked(PlayerState state);
}
