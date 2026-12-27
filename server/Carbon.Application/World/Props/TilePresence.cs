// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Props;

/// <summary>Which living player stands on a tile or near it. Call under the world lock.</summary>
internal sealed class TilePresence(PlayerRegistry players, WorldSimulation simulation, float tileSize)
{
    /// <summary>Whether a living player stands on the world tile, so a prop due there waits instead of growing into them.</summary>
    public bool IsStoodOn(int tileX, int tileY)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if (state.IsDead || !simulation.Entities.IsAlive(state.Entity) || !simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
            if ((int)MathF.Floor(position.X / tileSize) == tileX && (int)MathF.Floor(position.Y / tileSize) == tileY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a living player is within <paramref name="radius"/> tiles of the tile; never when it is 0 or less.</summary>
    public bool IsNear(int tileX, int tileY, int radius)
    {
        if (radius <= 0)
        {
            return false;
        }

        float reach = (radius + 0.5f) * tileSize;
        Vector2 center = new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);
        foreach (KeyValuePair<ulong, PlayerState> kvp in players)
        {
            PlayerState state = kvp.Value;
            if (!state.IsDead && simulation.Entities.IsAlive(state.Entity) && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, center) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }
}
