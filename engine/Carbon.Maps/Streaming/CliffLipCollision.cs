// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Navigation;
using Carbon.Maps.Topography;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Separation;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Keeps a body on high ground behind the lips of the south and diagonal cliff faces drawn on raised tiles.
/// </summary>
internal sealed class CliffLipCollision
{
    private const float InvSqrt2 = 0.70710678f;

    private readonly TileGround _ground;
    private readonly BridgeDecks _decks;
    private readonly TileWalkabilityGrid _walkability;
    private readonly CliffSurface _surface;
    private readonly float _tileSize;

    public CliffLipCollision(TileGround ground, BridgeDecks decks, TileWalkabilityGrid walkability, CliffSurface surface)
    {
        _ground = ground;
        _decks = decks;
        _walkability = walkability;
        _surface = surface;
        _tileSize = ground.TileSize;
    }

    /// <summary>Pushes a circle back from the lips around it; a water creature has no deck to stand on.</summary>
    public bool Push(ref Vector2 position, float radius, uint terrainMask, bool waterBound, ref Vector2 pushNormal)
    {
        int currentTileX = (int)MathF.Floor(position.X / _tileSize);
        int currentTileY = (int)MathF.Floor(position.Y / _tileSize);
        byte currentHeight = _surface.HeightLevelAt(position);
        if (currentHeight == 0 || (!waterBound && _decks.IsBridgeAt(currentTileX, currentTileY)))
        {
            return false;
        }

        bool collided = false;
        float cliffH = MathF.Min(TopographyRules.CliffFaceHeight, _tileSize * 0.5f);
        int minTx = (int)MathF.Floor((position.X - radius) / _tileSize);
        int maxTx = (int)MathF.Floor((position.X + radius) / _tileSize);
        int minTy = (int)MathF.Floor((position.Y - radius) / _tileSize);
        int maxTy = (int)MathF.Floor((position.Y + radius + cliffH) / _tileSize);

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                MapTile tile = _ground.PeekTile(tx, ty);
                if (tile.HeightLevel != currentHeight || (!waterBound && _decks.IsBridgeAt(tx, ty)))
                {
                    continue;
                }

                byte southHeight = _ground.PeekTile(tx, ty + 1).HeightLevel;
                if (southHeight >= currentHeight || _walkability.CanTraverse(tx, ty, tx, ty + 1, terrainMask))
                {
                    continue;
                }

                collided |= this.PushFromTile(ref position, radius, tx, ty, currentHeight, terrainMask, cliffH, ref pushNormal);
            }
        }

        return collided;
    }

    // One tile with a drop to the south: a slant when it drops to one side only and goes on to the north, else a band.
    private bool PushFromTile(
        ref Vector2 position,
        float radius,
        int tx,
        int ty,
        byte height,
        uint terrainMask,
        float cliffH,
        ref Vector2 pushNormal)
    {
        byte northHeight = _ground.PeekTile(tx, ty - 1).HeightLevel;
        byte eastHeight = _ground.PeekTile(tx + 1, ty).HeightLevel;
        byte westHeight = _ground.PeekTile(tx - 1, ty).HeightLevel;
        // The lip is drawn by height alone: only a jumper takes a step for none. A walker onto a deck does not.
        bool jumping = TerrainMask.IsJumping(terrainMask);
        bool eastDrop = eastHeight < height && !(jumping && _walkability.CanTraverse(tx, ty, tx + 1, ty, terrainMask));
        bool westDrop = westHeight < height && !(jumping && _walkability.CanTraverse(tx, ty, tx - 1, ty, terrainMask));

        float x = tx * _tileSize;
        float y = ty * _tileSize;
        float s = _tileSize;

        if ((eastDrop ^ westDrop) && northHeight == height)
        {
            Vector2 p0 = eastDrop ? new Vector2(x, y + s - cliffH) : new Vector2(x, y - cliffH);
            Vector2 p1 = eastDrop ? new Vector2(x + s, y - cliffH) : new Vector2(x + s, y + s - cliffH);
            Vector2 lipNormal = eastDrop ? new Vector2(-InvSqrt2, -InvSqrt2) : new Vector2(InvSqrt2, -InvSqrt2);
            return PushFromSlant(ref position, radius, [p0, p1, new Vector2(x + s, y + s), new Vector2(x, y + s)], lipNormal, ref pushNormal);
        }

        float effectiveH = northHeight < height ? MathF.Min(cliffH, MathF.Max(0f, s - (2f * radius))) : cliffH;
        return effectiveH > 0f && PushFromBand(ref position, radius, new Vector2(x, y + s - effectiveH), new Vector2(x + s, y + s), ref pushNormal);
    }

    private static bool PushFromBand(ref Vector2 position, float radius, Vector2 min, Vector2 max, ref Vector2 pushNormal)
    {
        Vector2 north = new(0f, -1f);
        if (position.X >= min.X && position.X <= max.X && position.Y >= min.Y && position.Y <= max.Y)
        {
            position = new Vector2(position.X, min.Y - radius);
            pushNormal += north;
            return true;
        }

        Vector2 nearest = new(Math.Clamp(position.X, min.X, max.X), Math.Clamp(position.Y, min.Y, max.Y));
        return CirclePush.Away(ref position, radius, nearest, north, ref pushNormal);
    }

    // The corners: the two of the slanting lip first, then the southeast and the southwest corner of the tile.
    private static bool PushFromSlant(
        ref Vector2 position,
        float radius,
        ReadOnlySpan<Vector2> corners,
        Vector2 lipNormal,
        ref Vector2 pushNormal)
    {
        float minTopY = MathF.Min(corners[0].Y, corners[1].Y);
        if (position.X + radius < corners[3].X || position.X - radius > corners[2].X ||
            position.Y + radius < minTopY || position.Y - radius > corners[2].Y)
        {
            return false;
        }

        float d0 = Vector2.Dot(position - corners[0], lipNormal);
        if (d0 <= 0f && position.X >= corners[3].X && position.X <= corners[2].X && position.Y <= corners[2].Y)
        {
            position += lipNormal * (radius - d0);
            pushNormal += lipNormal;
            return true;
        }

        return CirclePush.Away(ref position, radius, Outline2D.Nearest(position, corners), lipNormal, ref pushNormal);
    }
}
