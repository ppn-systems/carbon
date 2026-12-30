// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What others are told of a player. Call under the world lock.</summary>
internal interface IPlayerUpdates
{
    /// <summary>Stages the gear the player is seen wearing.</summary>
    void StageEquipment(PlayerState state, Vector2 worldPos);

    /// <summary>Stages the player's stats.</summary>
    void StageStats(PlayerState state, bool leveledUp);
}
