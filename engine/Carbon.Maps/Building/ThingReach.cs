// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Maps.Building;

/// <summary>How far from a thing on a tile a player may use it.</summary>
/// <param name="Tiles">The distance in tiles.</param>
/// <param name="Measure">How the distance is measured.</param>
public readonly record struct ThingReach(float Tiles, ReachMeasure Measure)
{
    /// <summary>Gets the whole tiles of the distance, for a search around the player's tile.</summary>
    public int WholeTiles => (int)MathF.Ceiling(this.Tiles);

    /// <summary>Gets the reach <paramref name="slackTiles"/> farther, for a window that must not close on a step at the edge.</summary>
    public ThingReach Widened(float slackTiles) => this with { Tiles = this.Tiles + slackTiles };

    /// <summary>Gets whether a player at <paramref name="playerPos"/> is within reach of the thing on the tile.</summary>
    public bool Covers(Vector2 playerPos, float tileSize, int tileX, int tileY)
    {
        if (this.Measure == ReachMeasure.TileSquare)
        {
            int dx = (int)MathF.Floor(playerPos.X / tileSize) - tileX;
            int dy = (int)MathF.Floor(playerPos.Y / tileSize) - tileY;
            return Math.Abs(dx) <= this.Tiles && Math.Abs(dy) <= this.Tiles;
        }

        float max = this.Tiles * tileSize;
        return Vector2.DistanceSquared(playerPos, new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize)) <= max * max;
    }

    /// <summary>Gets the longest straight line in world units from the middle of the thing's tile to a player it covers.</summary>
    public float FarthestPx(float tileSize) => this.Measure == ReachMeasure.TileSquare
        ? (this.WholeTiles + 1) * tileSize * MathF.Sqrt(2f)
        : this.Tiles * tileSize;
}
