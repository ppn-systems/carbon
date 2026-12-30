// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players;

/// <summary>What a won hunt pays. Call under the world lock.</summary>
internal interface IHuntPayout
{
    /// <summary>Pays the hunt if the player can take it now.</summary>
    bool TryWinLocked(PlayerState state, TreasureHunt hunt);
}
