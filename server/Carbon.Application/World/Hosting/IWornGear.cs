// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What follows a change of the items a player wears or holds. Call under the world lock.</summary>
internal interface IWornGear
{
    /// <summary>Recomputes the player's derived stats after what they wear, hold or have learned changed.</summary>
    void RecomputeStats(PlayerState state);

    /// <summary>Broadcasts the player's visible armor and held weapon to nearby players (after an item broke, ADR-035).</summary>
    void BroadcastEquipment(PlayerState state);
}
