// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    // The tick walks the tiles around a player. A position far enough out overflows those loops and they never end, so a
    // player who is out there, whatever put them, is brought back before anything reads the position.
    private void KeepPlayersInBoundsLocked()
    {
        float limit = AdminTileLimits.MaxTileFromOrigin * this.TileSize;
        float farEdge = limit + this.TileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            if (position.X >= -limit && position.X < farEdge && position.Y >= -limit && position.Y < farEdge)
            {
                continue;
            }

            Vector2 kept = new(Keep(position.X, limit), Keep(position.Y, limit));
            _simulation.Entities.GetTransform(state.Entity).Position = kept;
            _simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, kept));
        }
    }

    private static float Keep(float coordinate, float limit) =>
        float.IsNaN(coordinate) ? 0f : Math.Clamp(coordinate, -limit, limit);
}
