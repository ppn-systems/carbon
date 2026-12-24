// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Stops the meal, the cast and the rest of a player who is disturbed. Call under the world lock.</summary>
internal interface IMealInterrupts
{
    void InterruptOnDamage(PlayerState victim);
}
