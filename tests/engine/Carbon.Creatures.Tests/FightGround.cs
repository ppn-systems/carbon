// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Navigation;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Testing;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Walls, water of a depth tier and mud: walls stop rays and bodies, water and mud only change how fast a collider goes,
/// and water a collider may not enter has no speed at all.
/// </summary>
internal sealed class FightGround : IWorldPhysics2D, ITileWalkabilityGrid
{
    public const float Tile = 32f;

    private readonly TileObstacleGrid _walls;
    private readonly byte[] _water;
    private readonly bool[] _mud;
    private readonly int _size;

    public FightGround(int size)
    {
        _size = size;
        _walls = new TileObstacleGrid(size, size, Tile);
        _water = new byte[size * size];
        _mud = new bool[size * size];
    }

    public void Wall(int x, int y) => _walls.SetSolid(x, y, true);

    public void Water(int left, int top, int right, int bottom, byte tier)
    {
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                _water[(y * _size) + x] = tier;
            }
        }
    }

    public void Mud(int left, int top, int right, int bottom)
    {
        for (int y = top; y <= bottom; y++)
        {
            for (int x = left; x <= right; x++)
            {
                _mud[(y * _size) + x] = true;
            }
        }
    }

    public float GetMoveSpeedMultiplier(Vector2 worldPosition) => this.GetMoveSpeedMultiplier(worldPosition, uint.MaxValue);

    public float GetMoveSpeedMultiplier(Vector2 worldPosition, uint terrainMask)
    {
        int x = (int)MathF.Floor(worldPosition.X / Tile);
        int y = (int)MathF.Floor(worldPosition.Y / Tile);
        if (!_walls.IsInBounds(x, y))
        {
            return 0f;
        }

        int tier = _water[(y * _size) + x];
        if (!TerrainMask.AllowsWaterTier(terrainMask, tier))
        {
            return 0f;
        }

        if (tier > 0)
        {
            return TerrainMask.IsWaterBound(terrainMask) ? 1f : 0.6f;
        }

        return _mud[(y * _size) + x] ? 0.5f : 1f;
    }

    public bool ResolveCircleCollision(ref Vector2 position, float radius, out Vector2 pushNormal) =>
        _walls.ResolveCircle(ref position, radius, out pushNormal);

    public bool ResolveAabbCollision(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal) =>
        _walls.ResolveAabb(ref position, in localBox, out pushNormal);

    public bool Raycast(in Ray2D ray, out RaycastHit2D hit) => _walls.Raycast(in ray, out hit);

    public TileWalkability GetWalkability(int worldTileX, int worldTileY) =>
        this.IsWalkable(worldTileX, worldTileY) ? TileWalkability.WalkableNormal : TileWalkability.Impassable;

    public float GetMoveCost(int worldTileX, int worldTileY) => 1f;

    public bool IsWalkable(int worldTileX, int worldTileY) =>
        _walls.IsInBounds(worldTileX, worldTileY) && !_walls.IsSolid(worldTileX, worldTileY);

    public byte GetHeightLevel(int worldTileX, int worldTileY) => 0;

    public bool CanTraverse(int fromX, int fromY, int toX, int toY) => this.IsWalkable(toX, toY);
}
