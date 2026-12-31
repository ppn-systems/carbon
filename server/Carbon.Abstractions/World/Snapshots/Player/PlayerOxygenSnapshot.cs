// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Abstractions.World.Snapshots.Player;

/// <summary>The local player's swim state and oxygen (ADR-032 D12), sent to the owner only.</summary>
/// <param name="SwimState">0 walking, 1 wading, 2 swimming, 3 diving.</param>
/// <param name="DepthTier">Water depth tier under the player (0 dry … 5 abyss).</param>
/// <param name="OxygenMs">Oxygen left, in milliseconds of diving.</param>
/// <param name="MaxOxygenMs">The full oxygen pool, in milliseconds.</param>
public readonly record struct PlayerOxygenSnapshot(byte SwimState, byte DepthTier, uint OxygenMs, uint MaxOxygenMs);
