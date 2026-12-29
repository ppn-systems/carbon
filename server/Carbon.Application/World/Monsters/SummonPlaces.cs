// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Physics.Shapes;

namespace Carbon.Application.World.Monsters;

/// <summary>Where a summoned monster can stand beside its caller.</summary>
internal sealed class SummonPlaces(ChunkWorld2D chunkWorld, float tileSize)
{
    /// <summary>
    /// The place <paramref name="wanted"/> if the summoned can stand there and the caller has a way to it as the summoned
    /// moves (ADR-144), else the caller's own place; <see langword="false"/> when neither will do, for better no minion than
    /// one stuck in a wall of its own.
    /// </summary>
    public bool TryPlace(Vector2 caller, Vector2 wanted, uint terrain, out Vector2 place)
    {
        // Placed by the ground the summoned species can stand on: the base grid is the walker's, to which deep water is a
        // wall and the shore is open.
        ITileWalkabilityGrid? ground = chunkWorld.NavGrid?.ForTerrainMask(terrain);
        place = wanted;
        Ray2D way = new(caller, wanted - caller, Vector2.Distance(caller, wanted));
        if (this.CanStand(ground, wanted) && !chunkWorld.Physics.RaycastWay(in way, terrain, out _))
        {
            return true;
        }

        place = caller;
        return this.CanStand(ground, caller);
    }

    private bool CanStand(ITileWalkabilityGrid? ground, Vector2 at) =>
        ground is null || ground.IsWalkable(TileSpace.TileOf(at.X, tileSize), TileSpace.TileOf(at.Y, tileSize));
}
