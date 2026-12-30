// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>A player's sleep, as the world ends it. Call under the world lock.</summary>
internal interface ISleepEnd
{
    /// <summary>Wakes the player.</summary>
    void WakeLocked(PlayerState state);
}
