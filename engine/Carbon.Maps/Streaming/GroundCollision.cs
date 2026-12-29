// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Separation;

namespace Carbon.Maps.Streaming;

/// <summary>
/// The ground as a wall: solid tiles, the water a body cannot enter, and the steps in height it cannot take. A step that
/// is a cut corner is stopped at its diagonal face (<see cref="CutCornerCollision"/>).
/// </summary>
internal sealed class GroundCollision
{
    private readonly TileGround _ground;
    private readonly BridgeDecks _decks;
    private readonly TileWalkabilityGrid _walkability;
    private readonly CliffSurface _surface;
    private readonly CutCornerCollision _corners;
    private readonly float _tileSize;

    public GroundCollision(TileGround ground, BridgeDecks decks, TileWalkabilityGrid walkability, CliffSurface surface, CutCornerCollision corners)
    {
        _ground = ground;
        _decks = decks;
        _walkability = walkability;
        _surface = surface;
        _corners = corners;
        _tileSize = ground.TileSize;
    }

    /// <summary>Pushes a circle out of the tiles around it, row by row, from wherever the earlier ones left it.</summary>
    public bool Push(ref Vector2 position, float radius, uint terrainMask, ref Vector2 pushNormal)
    {
        bool collided = false;
        int minTileX = (int)MathF.Floor((position.X - radius) / _tileSize);
        int maxTileX = (int)MathF.Floor((position.X + radius) / _tileSize);
        int minTileY = (int)MathF.Floor((position.Y - radius) / _tileSize);
        int maxTileY = (int)MathF.Floor((position.Y + radius) / _tileSize);

        int currentTileX = (int)MathF.Floor(position.X / _tileSize);
        int currentTileY = (int)MathF.Floor(position.Y / _tileSize);
        MapTile currentTile = _ground.PeekTile(currentTileX, currentTileY);
        byte currentHeight = _surface.HeightLevelAt(position, currentTileX, currentTileY, currentTile.HeightLevel);
        bool inChamferCutaway = currentHeight != currentTile.HeightLevel;
        bool waterBound = TerrainMask.IsWaterBound(terrainMask);
        bool currentHasDeck = !waterBound && _decks.IsBridgeAt(currentTileX, currentTileY);

        for (int ty = minTileY; ty <= maxTileY; ty++)
        {
            for (int tx = minTileX; tx <= maxTileX; tx++)
            {
                bool isCurrent = tx == currentTileX && ty == currentTileY;
                MapTile tile = isCurrent ? currentTile : _ground.PeekTile(tx, ty);
                bool hasDeck = isCurrent ? currentHasDeck : !waterBound && _decks.IsBridgeAt(tx, ty);
                bool isImpassable = ClosedGround.Closes(in tile, hasDeck, terrainMask);

                if (!isImpassable && !hasDeck && !currentHasDeck && tile.HeightLevel > currentHeight &&
                    _surface.TryGetCutCorner(tx, ty, tile.HeightLevel, out ChamferSide side, out byte lowerHeight) &&
                    lowerHeight == currentHeight)
                {
                    if (!_walkability.IsOpen(tx, ty, in tile, terrainMask))
                    {
                        isImpassable = true;
                    }
                    else
                    {
                        if (!CanJumpBetween(terrainMask, currentHeight, tile.HeightLevel))
                        {
                            collided |= _corners.Push(ref position, radius, tx, ty, side, ref pushNormal);
                        }

                        continue;
                    }
                }

                if (!isImpassable && !hasDeck && !currentHasDeck && !isCurrent)
                {
                    // Out of a cut corner the body stands lower than its tile says, so the step is judged by that height.
                    isImpassable = inChamferCutaway
                        ? !_walkability.IsOpen(tx, ty, in tile, terrainMask) ||
                            (tile.HeightLevel != currentHeight && !CanJumpBetween(terrainMask, currentHeight, tile.HeightLevel))
                        : !_walkability.CanTraverse(currentTileX, currentTileY, in currentTile, tx, ty, in tile, terrainMask);
                }

                if (!isImpassable)
                {
                    continue;
                }

                float tileMinX = tx * _tileSize;
                float tileMinY = ty * _tileSize;
                Vector2 nearest = new(
                    Math.Clamp(position.X, tileMinX, tileMinX + _tileSize),
                    Math.Clamp(position.Y, tileMinY, tileMinY + _tileSize));
                collided |= CirclePush.Away(ref position, radius, nearest, new Vector2(0f, -1f), ref pushNormal);
            }
        }

        return collided;
    }

    private static bool CanJumpBetween(uint terrainMask, byte from, byte to) =>
        TerrainMask.IsJumping(terrainMask) && Math.Abs(to - from) <= 1;
}
