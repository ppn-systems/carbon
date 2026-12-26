// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What follows a change of the items a player wears or holds. Call under the world lock.</summary>
internal interface IWornGear
{
    /// <summary>Recomputes the player's derived stats from level, gear and progression.</summary>
    void RecomputeDerivedStats(PlayerState state);

    /// <summary>Takes <paramref name="hotbarSlot"/> into the hand and recomputes for what it holds.</summary>
    void RecomputeDerivedStats(PlayerState state, byte hotbarSlot);

    /// <summary>Broadcasts the player's visible armor and held weapon to nearby players (after an item broke, ADR-035).</summary>
    void BroadcastEquipment(PlayerState state);
}
