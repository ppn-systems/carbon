// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Quests;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What the quests count of a player's deeds. Call under the world lock.</summary>
internal interface IDeedCounts
{
    /// <summary>Counts the deed toward the player's quests.</summary>
    void OnPlayerDeedLocked(PlayerState state, PlayerDeed deed, uint target, int count = 1);
}
