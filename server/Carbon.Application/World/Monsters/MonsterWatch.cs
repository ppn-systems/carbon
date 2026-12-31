// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Visibility;
using Carbon.Creatures;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Monsters;

/// <summary>
/// ADR-112 D1: a monster is distant when no living player is within the view radius plus eight tiles.
/// Call under the world lock.
/// </summary>
internal sealed class MonsterWatch(
    CreatureSystems creatures,
    AoiReplicator replication,
    float tileSize,
    PlayerRegistry players,
    WorldSimulation simulation)
{
    private const int UnwatchedMarginTiles = 8;

    /// <summary>Tells the monster AI where the living players are.</summary>
    public void StepLocked()
    {
        creatures.Ai.WatchRadius = replication.ViewRadius + (UnwatchedMarginTiles * tileSize);
        creatures.Ai.ClearWatchers();
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if (!state.IsDead && simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasTransform(state.Entity))
            {
                creatures.Ai.AddWatcher(simulation.Entities.GetTransform(state.Entity).Position);
            }
        }
    }
}
