// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Topography;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Separation;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Sliding circle-vs-world collision: solid tiles and cliff edges, natural prop trunks, point-of-interest
/// footprints and constructed buildings. Reads the world without generating chunks.
/// </summary>
internal sealed class WorldCollision
{
    private const float InvSqrt2 = 0.70710678f;

    private enum ChamferSide : byte
    {
        None = 0,
        Southwest = 1,
        Southeast = 2,
    }

    private readonly ChunkWorld2D _world;
    private readonly float _tileSize;
    private readonly TrunkCollision _trunks;
    private readonly BuildingCollision _buildings;

    /// <summary>Initializes a new instance of the <see cref="WorldCollision"/> class.</summary>
    /// <param name="world">The world to collide against.</param>
    public WorldCollision(ChunkWorld2D world)
    {
        _world = world;
        _tileSize = world.TileSize;
        _trunks = new TrunkCollision(world);
        _buildings = new BuildingCollision(world.Buildings, world.TileSize);
    }

    /// <summary>
    /// Resolves a circle against the terrain as a collider with <paramref name="terrainMask"/> sees it (see
    /// <see cref="TerrainMask"/>): a walker wades, a swimmer also enters deep water, and a water creature is held
    /// inside the depth tiers it lives in, with dry land and other tiers as walls (ADR-032 D14).
    /// </summary>
    /// <param name="position">Entity position in world coordinates, modified in place to slide around obstacles.</param>
    /// <param name="radius">Entity collision radius.</param>
    /// <param name="terrainMask">The collider's collision mask.</param>
    /// <param name="pushNormal">Combined surface push normal if a collision occurred; otherwise Vector2.Zero.</param>
    /// <returns>True if a collision was resolved; otherwise false.</returns>
    public bool Resolve(ref Vector2 position, float radius, uint terrainMask, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        bool collided = false;

        // 1. Terrain collision against solid tiles (rivers, ocean, cliffs)
        int minTileX = (int)MathF.Floor((position.X - radius) / _tileSize);
        int maxTileX = (int)MathF.Floor((position.X + radius) / _tileSize);
        int minTileY = (int)MathF.Floor((position.Y - radius) / _tileSize);
        int maxTileY = (int)MathF.Floor((position.Y + radius) / _tileSize);

        int currentTileX = (int)MathF.Floor(position.X / _tileSize);
        int currentTileY = (int)MathF.Floor(position.Y / _tileSize);
        byte currentTileHeight = _world.PeekTileAtWorld(currentTileX, currentTileY).HeightLevel;
        byte currentHeight = this.SampleSurfaceHeightLevel(position, currentTileX, currentTileY);
        bool inChamferCutaway = currentHeight != currentTileHeight;
        bool waterBound = TerrainMask.IsWaterBound(terrainMask);
        bool currentHasDeck = !waterBound && _world.IsBridgeAtWorld(currentTileX, currentTileY);

        for (int ty = minTileY; ty <= maxTileY; ty++)
        {
            for (int tx = minTileX; tx <= maxTileX; tx++)
            {
                MapTile tile = _world.PeekTileAtWorld(tx, ty);
                bool hasDeck = !waterBound && _world.IsBridgeAtWorld(tx, ty);
                bool swimsHere = WaterWading.IsWater(tile.Biome) && TerrainMask.AllowsWaterTier(terrainMask, (int)WaterDepth.TierOf(tile));
                bool isImpassable = waterBound ? !swimsHere : !hasDeck && tile.IsSolid && !swimsHere;

                if (!isImpassable && !hasDeck && !currentHasDeck && tile.HeightLevel > currentHeight &&
                    this.TryGetChamfer(tx, ty, tile.HeightLevel, out ChamferSide chamferSide, out byte chamferLower) &&
                    chamferLower == currentHeight)
                {
                    if (!_world.NavGrid.IsOpen(tx, ty, terrainMask))
                    {
                        isImpassable = true;
                    }
                    else
                    {
                        bool canJump = TerrainMask.IsJumping(terrainMask) && Math.Abs(tile.HeightLevel - currentHeight) <= 1;
                        if (!canJump && this.ResolveCircleVsChamferTile(ref position, radius, tx, ty, chamferSide, ref pushNormal))
                        {
                            collided = true;
                        }

                        continue;
                    }
                }

                if (!isImpassable && !hasDeck && !currentHasDeck && (tx != currentTileX || ty != currentTileY))
                {
                    if (!inChamferCutaway)
                    {
                        if (!_world.NavGrid.CanTraverse(currentTileX, currentTileY, tx, ty, terrainMask))
                        {
                            isImpassable = true;
                        }
                    }
                    else if (!_world.NavGrid.IsOpen(tx, ty, terrainMask))
                    {
                        isImpassable = true;
                    }
                    else if (tile.HeightLevel != currentHeight &&
                        !(TerrainMask.IsJumping(terrainMask) && Math.Abs(tile.HeightLevel - currentHeight) <= 1))
                    {
                        isImpassable = true;
                    }
                }

                if (!isImpassable)
                {
                    continue;
                }

                float tileMinX = tx * _tileSize;
                float tileMinY = ty * _tileSize;
                float tileMaxX = tileMinX + _tileSize;
                float tileMaxY = tileMinY + _tileSize;

                Vector2 nearest = new(Math.Clamp(position.X, tileMinX, tileMaxX), Math.Clamp(position.Y, tileMinY, tileMaxY));
                collided |= CirclePush.Away(ref position, radius, nearest, new Vector2(0f, -1f), ref pushNormal);
            }
        }

        // 1b. Align grounded high-ground traversal with the 2.5D South/diagonal cliff faces drawn on elevated tiles.
        this.ResolveHighGroundCliffLips(ref position, radius, terrainMask, waterBound, ref pushNormal, ref collided);

        collided |= _trunks.Push(ref position, radius, ref pushNormal);

        // 3. Resolve continuous collision against constructed building structures (walls, closed doors, pillars, furniture)
        if (_buildings.Push(ref position, radius, out Vector2 buildingPushNormal))
        {
            collided = true;
            pushNormal += buildingPushNormal;
        }

        if (pushNormal.LengthSquared() > 0.0001f)
        {
            pushNormal = Vector2.Normalize(pushNormal);
        }

        return collided;
    }

    /// <summary>
    /// Samples the visual/walkable height level at <paramref name="position"/>, treating the cut-away grass
    /// triangles of 45° chamfered corners as belonging to the lower terrain height.
    /// </summary>
    public byte SampleSurfaceHeightLevel(Vector2 position)
    {
        int tx = (int)MathF.Floor(position.X / _tileSize);
        int ty = (int)MathF.Floor(position.Y / _tileSize);
        return this.SampleSurfaceHeightLevel(position, tx, ty);
    }

    private byte SampleSurfaceHeightLevel(Vector2 position, int tx, int ty)
    {
        byte tileHeight = _world.PeekTileAtWorld(tx, ty).HeightLevel;
        if (!this.TryGetChamfer(tx, ty, tileHeight, out ChamferSide side, out byte lowerHeight))
        {
            return tileHeight;
        }

        float u = position.X - (tx * _tileSize);
        float v = position.Y - (ty * _tileSize);
        bool inCutaway = side == ChamferSide.Southwest ? u < v : u + v > _tileSize;
        return inCutaway ? lowerHeight : tileHeight;
    }

    private bool TryGetChamfer(int tx, int ty, byte tileHeight, out ChamferSide side, out byte lowerHeight)
    {
        // Lowlands have no cliff to cut, and no neighbour is looked at.
        if (tileHeight == 0 || !ChamferRule.TryGet(
                tileHeight,
                _world.PeekTileAtWorld(tx, ty - 1).HeightLevel,
                _world.PeekTileAtWorld(tx + 1, ty).HeightLevel,
                _world.PeekTileAtWorld(tx, ty + 1).HeightLevel,
                _world.PeekTileAtWorld(tx - 1, ty).HeightLevel,
                out bool eastCorner,
                out lowerHeight))
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        side = eastCorner ? ChamferSide.Southeast : ChamferSide.Southwest;
        return true;
    }

    private bool ResolveCircleVsChamferTile(
        ref Vector2 position,
        float radius,
        int tx,
        int ty,
        ChamferSide side,
        ref Vector2 pushNormal)
    {
        float x = tx * _tileSize;
        float y = ty * _tileSize;
        float s = _tileSize;

        if (side == ChamferSide.Southwest)
        {
            Vector2 t0 = new(x, y);
            Vector2 t1 = new(x + s, y);
            Vector2 t2 = new(x + s, y + s);
            Vector2 diagNormal = new(-InvSqrt2, InvSqrt2);
            return ResolveCircleVsCliffTriangle(ref position, radius, x, x + s, y, y + s, t0, t1, t2, t0, diagNormal, isSouthwest: true, ref pushNormal);
        }
        else
        {
            Vector2 t0 = new(x, y);
            Vector2 t1 = new(x + s, y);
            Vector2 t2 = new(x, y + s);
            Vector2 diagNormal = new(InvSqrt2, InvSqrt2);
            return ResolveCircleVsCliffTriangle(ref position, radius, x, x + s, y, y + s, t0, t1, t2, t1, diagNormal, isSouthwest: false, ref pushNormal);
        }
    }

    private static bool ResolveCircleVsCliffTriangle(
        ref Vector2 position,
        float radius,
        float minX,
        float maxX,
        float minY,
        float maxY,
        Vector2 t0,
        Vector2 t1,
        Vector2 t2,
        Vector2 diagOrigin,
        Vector2 diagNormal,
        bool isSouthwest,
        ref Vector2 pushNormal)
    {
        if (position.X + radius < minX || position.X - radius > maxX ||
            position.Y + radius < minY || position.Y - radius > maxY)
        {
            return false;
        }

        float dDiag = Vector2.Dot(position - diagOrigin, diagNormal);
        bool inUpperBounds = isSouthwest
            ? position.Y >= minY && position.X <= maxX
            : position.Y >= minY && position.X >= minX;
        if (dDiag <= 0f && inUpperBounds)
        {
            position += diagNormal * (radius - dDiag);
            pushNormal += diagNormal;
            return true;
        }

        return CirclePush.Away(ref position, radius, Outline2D.Nearest(position, [t0, t1, t2]), diagNormal, ref pushNormal);
    }

    private void ResolveHighGroundCliffLips(
        ref Vector2 position,
        float radius,
        uint terrainMask,
        bool waterBound,
        ref Vector2 pushNormal,
        ref bool collided)
    {
        int currentTileX = (int)MathF.Floor(position.X / _tileSize);
        int currentTileY = (int)MathF.Floor(position.Y / _tileSize);
        byte currentHeight = this.SampleSurfaceHeightLevel(position, currentTileX, currentTileY);
        if (currentHeight == 0 || (!waterBound && _world.IsBridgeAtWorld(currentTileX, currentTileY)))
        {
            return;
        }

        float cliffH = MathF.Min(TopographyRules.CliffFaceHeight, _tileSize * 0.5f);
        int minTx = (int)MathF.Floor((position.X - radius) / _tileSize);
        int maxTx = (int)MathF.Floor((position.X + radius) / _tileSize);
        int minTy = (int)MathF.Floor((position.Y - radius) / _tileSize);
        int maxTy = (int)MathF.Floor((position.Y + radius + cliffH) / _tileSize);

        for (int ty = minTy; ty <= maxTy; ty++)
        {
            for (int tx = minTx; tx <= maxTx; tx++)
            {
                MapTile tile = _world.PeekTileAtWorld(tx, ty);
                if (tile.HeightLevel != currentHeight || (!waterBound && _world.IsBridgeAtWorld(tx, ty)))
                {
                    continue;
                }

                byte southHeight = _world.PeekTileAtWorld(tx, ty + 1).HeightLevel;
                if (southHeight >= currentHeight || _world.NavGrid.CanTraverse(tx, ty, tx, ty + 1, terrainMask))
                {
                    continue;
                }

                byte northHeight = _world.PeekTileAtWorld(tx, ty - 1).HeightLevel;
                byte eastHeight = _world.PeekTileAtWorld(tx + 1, ty).HeightLevel;
                byte westHeight = _world.PeekTileAtWorld(tx - 1, ty).HeightLevel;
                bool eastDrop = eastHeight < currentHeight && !_world.NavGrid.CanTraverse(tx, ty, tx + 1, ty, terrainMask);
                bool westDrop = westHeight < currentHeight && !_world.NavGrid.CanTraverse(tx, ty, tx - 1, ty, terrainMask);

                float x = tx * _tileSize;
                float y = ty * _tileSize;
                float s = _tileSize;

                if ((eastDrop ^ westDrop) && northHeight == currentHeight)
                {
                    const float InvSqrt2 = 0.70710678f;
                    Vector2 p0;
                    Vector2 p1;
                    Vector2 lipNormal;
                    if (eastDrop)
                    {
                        p0 = new Vector2(x, y + s - cliffH);
                        p1 = new Vector2(x + s, y - cliffH);
                        lipNormal = new Vector2(-InvSqrt2, -InvSqrt2);
                    }
                    else
                    {
                        p0 = new Vector2(x, y - cliffH);
                        p1 = new Vector2(x + s, y + s - cliffH);
                        lipNormal = new Vector2(InvSqrt2, -InvSqrt2);
                    }

                    Vector2 p2 = new(x + s, y + s);
                    Vector2 p3 = new(x, y + s);
                    if (ResolveCircleVsCliffQuad(ref position, radius, p0, p1, p2, p3, lipNormal, ref pushNormal))
                    {
                        collided = true;
                    }
                }
                else
                {
                    float effectiveH = northHeight < currentHeight
                        ? MathF.Min(cliffH, MathF.Max(0f, s - (2f * radius)))
                        : cliffH;
                    if (effectiveH > 0f && ResolveCircleVsSouthCliffBand(ref position, radius, x, y + s - effectiveH, x + s, y + s, ref pushNormal))
                    {
                        collided = true;
                    }
                }
            }
        }
    }

    private static bool ResolveCircleVsSouthCliffBand(
        ref Vector2 position,
        float radius,
        float minX,
        float minY,
        float maxX,
        float maxY,
        ref Vector2 pushNormal)
    {
        if (position.X >= minX && position.X <= maxX && position.Y >= minY && position.Y <= maxY)
        {
            position = new Vector2(position.X, minY - radius);
            pushNormal += new Vector2(0f, -1f);
            return true;
        }

        Vector2 nearest = new(Math.Clamp(position.X, minX, maxX), Math.Clamp(position.Y, minY, maxY));
        return CirclePush.Away(ref position, radius, nearest, new Vector2(0f, -1f), ref pushNormal);
    }

    private static bool ResolveCircleVsCliffQuad(
        ref Vector2 position,
        float radius,
        Vector2 p0,
        Vector2 p1,
        Vector2 p2,
        Vector2 p3,
        Vector2 lipNormal,
        ref Vector2 pushNormal)
    {
        float minTopY = MathF.Min(p0.Y, p1.Y);
        if (position.X + radius < p3.X || position.X - radius > p2.X ||
            position.Y + radius < minTopY || position.Y - radius > p2.Y)
        {
            return false;
        }

        float d0 = Vector2.Dot(position - p0, lipNormal);
        if (d0 <= 0f && position.X >= p3.X && position.X <= p2.X && position.Y <= p2.Y)
        {
            position += lipNormal * (radius - d0);
            pushNormal += lipNormal;
            return true;
        }

        return CirclePush.Away(ref position, radius, Outline2D.Nearest(position, [p0, p1, p2, p3]), lipNormal, ref pushNormal);
    }
}
