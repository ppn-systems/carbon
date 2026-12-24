// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Grants a player the power and potential a feat pays. Call under the world lock.</summary>
internal interface IPowerRewards
{
    void Grant(PlayerState state, ulong amount);
}
