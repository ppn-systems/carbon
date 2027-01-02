// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What lava does to a player on a tick. Call under the world lock.</summary>
internal interface ILavaBurns
{
    /// <summary>Burns the player who stands in it.</summary>
    void StepLocked(PlayerState state);
}
