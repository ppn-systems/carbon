// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether a player is carried by a boat or a mount. Call under the world lock.</summary>
internal interface IPlayerVehicles
{
    bool IsAboard(PlayerState state);

    bool IsRiding(PlayerState state);
}
