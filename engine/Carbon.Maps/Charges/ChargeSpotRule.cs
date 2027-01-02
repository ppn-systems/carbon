// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Physics.Raycast;

namespace Carbon.Maps.Charges;

/// <summary>
/// Where a charge can be set down: the one rule the server enforces and the client shows (ADR-229 D1, D2). Monsters, players,
/// pets and things on the ground take no tile. Reads only and allocates nothing; the server calls it under the world lock.
/// </summary>
public static class ChargeSpotRule
{
    /// <summary>
    /// The tiles of reach the server allows beyond the charge's own. The client judges from where it draws the hero, which a
    /// walking hero has left behind or run ahead of by the time the press is taken on a tick; without the slack a tile shown
    /// as free at the edge would be refused without a word. The client adds none.
    /// </summary>
    public const float StepSlackTiles = 0.5f;

    /// <summary>Judges a tile without changing anything.</summary>
    /// <param name="world">The world the hero stands in.</param>
    /// <param name="hero">Where the hero stands, in world units.</param>
    /// <param name="tileX">The aimed tile column.</param>
    /// <param name="tileY">The aimed tile row.</param>
    /// <param name="reachTiles">How far from the hero the charge is set down, to the centre of the tile.</param>
    public static ChargeSpot Judge(ChunkWorld2D world, Vector2 hero, int tileX, int tileY, float reachTiles)
    {
        ArgumentNullException.ThrowIfNull(world);
        Vector2 centre = TileSpace.Middle(tileX, tileY, world.TileSize);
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
