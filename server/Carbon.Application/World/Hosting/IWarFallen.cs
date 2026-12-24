// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Takes down a guild war fighter, who never dies on the battlefield. Call under the world lock.</summary>
internal interface IWarFallen
{
    void Down(PlayerState state, bool byEnemy);
}
