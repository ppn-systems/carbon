// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Players;

/// <summary>Whether a boat or a mount carries a player. Call under the world lock.</summary>
internal sealed class PlayerVehicles(IBoatRiding boats, IMountRiding mounts)
{
    public bool IsAboard(PlayerState state) => boats.IsAboardLocked(state);

    public bool IsRiding(PlayerState state) => mounts.IsRidingLocked(state);
}
