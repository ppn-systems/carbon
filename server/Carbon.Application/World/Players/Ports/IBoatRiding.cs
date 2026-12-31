// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The boat under a player, as the movement step asks about it. Call under the world lock.</summary>
internal interface IBoatRiding
{
    /// <summary>Gets whether a boat carries the player.</summary>
    bool IsAboardLocked(PlayerState state);

    /// <summary>Gets the speed of the hull the player rides.</summary>
    float HullSpeedLocked(PlayerState state);

    /// <summary>Wears the boat for the time it carried the player.</summary>
    void StepBoatWearLocked(PlayerState state, float dt);
}
