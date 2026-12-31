// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The mount under a player, as the movement step asks about it. Call under the world lock.</summary>
internal interface IMountRiding
{
    /// <summary>Gets whether a mount carries the player.</summary>
    bool IsRidingLocked(PlayerState state);

    /// <summary>Gets the speed of the mount the player rides, 0 on foot.</summary>
    float MountSpeedLocked(PlayerState state);

    /// <summary>Wears the mount for the time it carried the player.</summary>
    void StepMountWearLocked(PlayerState state, float dt);
}
