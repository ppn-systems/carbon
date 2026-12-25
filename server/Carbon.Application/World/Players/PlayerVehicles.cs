// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Boats;
using Carbon.Application.World.Mounts;

namespace Carbon.Application.World.Players;

/// <summary>Whether a boat or a mount carries a player. Call under the world lock.</summary>
internal sealed class PlayerVehicles(BoatService boats, MountService mounts)
{
    public bool IsAboard(PlayerState state) => boats.IsAboardLocked(state);

    public bool IsRiding(PlayerState state) => mounts.IsRidingLocked(state);
}
