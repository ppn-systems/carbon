// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What death and rebirth do to a player's rest and needs. Call under the world lock.</summary>
internal interface ISurvivalStates
{
    /// <summary>Stands a resting player up.</summary>
    void Wake(PlayerState state);

    /// <summary>Drops the meal, stands the player up and refills the needs.</summary>
    void ResetAfterDeath(PlayerState state);
}
