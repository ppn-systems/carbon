// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The loot a player walks over. Call under the world lock.</summary>
internal interface ILootSweep
{
    /// <summary>Collects what lies near the position.</summary>
    void CollectNearbyGroundLoot(PlayerState state, Vector2 playerPos);
}
