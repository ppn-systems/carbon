// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Outposts;

/// <summary>The players around an outpost: how near they are and who has fought there. Call under the world lock.</summary>
internal sealed class OutpostCrowd(PlayerRegistry players, WorldSimulation simulation, float tileSize)
{
    // Tiles beyond the layout within which a player counts as having fought at a fall.
    private const int FightMarginTiles = 8;

    /// <summary>Adds every player at the place to those who fought there.</summary>
    public void NoteFighters(OutpostPlace place)
    {
        float reach = (OutpostLayouts.Reach + FightMarginTiles) * tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            PlayerState state = pair.Value;
            if (!state.IsDead && simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, place.Centre) <= reach * reach)
            {
                _ = place.Fighters.Add(state.SourceCharacter.Id);
            }
        }
    }

    /// <summary>Gets how many tiles away the nearest player stands; <see cref="float.MaxValue"/> with none.</summary>
    public float NearestTiles(OutpostPlace place)
    {
        float nearest = float.MaxValue;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (simulation.Entities.HasTransform(pair.Value.Entity))
            {
                nearest = MathF.Min(
                    nearest, Vector2.DistanceSquared(simulation.Entities.GetTransform(pair.Value.Entity).Position, place.Centre));
            }
        }

        return nearest == float.MaxValue ? nearest : MathF.Sqrt(nearest) / tileSize;
    }
}
