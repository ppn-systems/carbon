// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Ends the bout of a fighter brought down, without anyone dying. Call under the world lock.</summary>
internal interface IBoutDefeats
{
    void Defeat(PlayerState state, bool byEnemy);
}
