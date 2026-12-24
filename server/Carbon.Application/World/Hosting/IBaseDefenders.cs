// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether a player is holding a base against a running battle. Call under the world lock.</summary>
internal interface IBaseDefenders
{
    bool IsDefendingLocked(PlayerState state);
}
