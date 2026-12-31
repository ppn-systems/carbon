// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Core.Spatial;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// The tick walks the tiles around a player. A position far enough out overflows those loops and they never end, so a
/// player who is out there, whatever put them, is brought back before anything reads the position.
/// Call under the world lock.
/// </summary>
internal sealed class WorldBounds(PlayerRegistry players, WorldSimulation simulation, float tileSize)
{
    /// <summary>Brings back every player who is past the farthest tile.</summary>
    public void KeepPlayersInsideLocked()
    {
        float limit = AdminTileLimits.MaxTileFromOrigin * tileSize;
        float farEdge = limit + tileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in players.Everyone)
        {
            PlayerState state = kvp.Value;
            if (!simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
            if (position.X >= -limit && position.X < farEdge && position.Y >= -limit && position.Y < farEdge)
            {
                continue;
            }

            Vector2 kept = new(Keep(position.X, limit), Keep(position.Y, limit));
            simulation.Entities.GetTransform(state.Entity).Position = kept;
            simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, kept));
        }
    }

    private static float Keep(float coordinate, float limit) =>
        float.IsNaN(coordinate) ? 0f : Math.Clamp(coordinate, -limit, limit);
}
