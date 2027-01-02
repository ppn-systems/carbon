// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Streaming;
using Carbon.Physics.Raycast;

namespace Carbon.Maps.Building;

/// <summary>
/// Where a charge can be set down: the one rule the server enforces and the client shows (ADR-229 D1, D2). Monsters, players,
/// pets and things on the ground take no tile. Reads only and allocates nothing; the server calls it under the world lock.
/// </summary>
public static class ChargeSpotRule
{
    /// <summary>Gets the point a charge on a tile lies at: its centre.</summary>
    /// <param name="tileX">World tile X.</param>
    /// <param name="tileY">World tile Y.</param>
    /// <param name="tileSize">World units per tile.</param>
    public static Vector2 CentreOf(int tileX, int tileY, float tileSize) => new((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize);

    /// <summary>Judges a tile without changing anything.</summary>
    /// <param name="world">The world the hero stands in.</param>
    /// <param name="hero">Where the hero stands, in world units.</param>
    /// <param name="tileX">The aimed tile column.</param>
    /// <param name="tileY">The aimed tile row.</param>
    /// <param name="reachTiles">How far from the hero the charge is set down, to the centre of the tile.</param>
    public static ChargeSpot Judge(ChunkWorld2D world, Vector2 hero, int tileX, int tileY, float reachTiles)
    {
        ArgumentNullException.ThrowIfNull(world);
        Vector2 centre = CentreOf(tileX, tileY, world.TileSize);
        float reach = reachTiles * world.TileSize;
        if (Vector2.DistanceSquared(hero, centre) > reach * reach)
        {
            return ChargeSpot.TooFar;
        }

        if (!world.NavGrid.IsWalkable(tileX, tileY))
        {
            return ChargeSpot.Taken;
        }

        return LineOfSight.IsClear(world.Physics, hero, centre) ? ChargeSpot.Free : ChargeSpot.Hidden;
    }
}
