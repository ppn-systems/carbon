// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Puts a fighter on foot for a duel. Call under the world lock.</summary>
internal interface IRiders
{
    void UnsaddleForDuel(PlayerState state);
}
