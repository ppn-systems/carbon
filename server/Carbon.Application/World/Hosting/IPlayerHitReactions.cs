// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What a blow does to a player beyond the health it takes. Call under the world lock.</summary>
internal interface IPlayerHitReactions
{
    /// <summary>Wears the boat, unsaddles, wakes and stops the meal of a player who was just hit.</summary>
    void OnHit(PlayerState state);
}
