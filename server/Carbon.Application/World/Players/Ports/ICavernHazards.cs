// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a cavern does to a player on a tick. Call under the world lock.</summary>
internal interface ICavernHazards
{
    /// <summary>Steps the hazards around the player.</summary>
    void StepLocked(PlayerState state);
}
