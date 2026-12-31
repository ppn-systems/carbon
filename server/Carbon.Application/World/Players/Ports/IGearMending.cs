// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>Gear that mends itself while a player wears it. Call under the world lock.</summary>
internal interface IGearMending
{
    /// <summary>Mends the player's gear for the time that passed.</summary>
    void MendEnchantedGearLocked(PlayerState state, float deltaSeconds);
}
