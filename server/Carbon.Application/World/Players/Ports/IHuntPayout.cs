// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players.Activities;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a won hunt pays. Call under the world lock.</summary>
internal interface IHuntPayout
{
    /// <summary>Pays the hunt if the player can take it now.</summary>
    bool TryWinLocked(PlayerState state, TreasureHunt hunt);
}
