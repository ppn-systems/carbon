// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Props;
using Carbon.Maps.Topography;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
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

    /// <summary>Initializes a new instance of the <see cref="WorldCollision"/> class.</summary>
    /// <param name="world">The world to collide against.</param>
    public WorldCollision(ChunkWorld2D world)
    {
        _world = world;
        _tileSize = world.TileSize;
    }

    /// <summary>
    /// Performs zero-allocation continuous spatial collision resolution for an entity against terrain and physical obstacles.
    /// Follows MMORPG sliding physics: prevents stepping on tree trunks or entering water/ores while allowing
    /// free passage underneath leafy canopies.
    /// </summary>
    /// <param name="position">Entity position in world coordinates, modified in-place to slide around obstacles.</param>
    /// <param name="radius">Entity collision radius.</param>
    /// <param name="pushNormal">Combined surface push normal if a collision occurred; otherwise Vector2.Zero.</param>
    /// <returns>True if a collision was resolved; otherwise false.</returns>
    public bool Resolve(ref Vector2 position, float radius, out Vector2 pushNormal) =>
        this.Resolve(ref position, radius, canSwim: false, out pushNormal);

    /// <summary>
    /// Resolves a circle against the terrain; a swimmer (<paramref name="canSwim"/>) passes through deep water, which
    /// blocks everything else (ADR-032 D10). Cliffs and height steps still block swimmers.
    /// </summary>
    /// <param name="position">Entity position in world coordinates, modified in place to slide around obstacles.</param>
    /// <param name="radius">Entity collision radius.</param>
    /// <param name="canSwim">Whether the entity can swim and dive.</param>
    /// <param name="pushNormal">Combined surface push normal if a collision occurred; otherwise Vector2.Zero.</param>
    /// <returns>True if a collision was resolved; otherwise false.</returns>
    public bool Resolve(ref Vector2 position, float radius, bool canSwim, out Vector2 pushNormal) =>
        this.Resolve(ref position, radius, canSwim ? ~TerrainMask.DeepWater : uint.MaxValue, out pushNormal);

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

                float closestX = Math.Clamp(position.X, tileMinX, tileMaxX);
                float closestY = Math.Clamp(position.Y, tileMinY, tileMaxY);
                Vector2 diff = position - new Vector2(closestX, closestY);
                float distSq = diff.LengthSquared();

                if (distSq < radius * radius)
                {
                    collided = true;
                    if (distSq > 0.0001f)
                    {
                        float dist = MathF.Sqrt(distSq);
                        Vector2 normal = diff / dist;
                        float penetration = radius - dist;
                        position += normal * penetration;
                        pushNormal += normal;
                    }
                    else
                    {
                        Vector2 normal = new(0f, -1f);
                        position += normal * radius;
                        pushNormal += normal;
                    }
                }
            }
        }

        // 1b. Align grounded high-ground traversal with the 2.5D South/diagonal cliff faces drawn on elevated tiles.
        this.ResolveHighGroundCliffLips(ref position, radius, terrainMask, waterBound, ref pushNormal, ref collided);

        // 2. Physical prop collision (tree trunks, mineral ore boulders, walls)
        // Free passage is permitted underneath tree canopies; collision applies only against the trunk footprint.
        float searchRadius = radius + 48f;
        float chunkSizeWorld = Chunk2D.Size * _tileSize;
        int minChunkX = (int)MathF.Floor((position.X - searchRadius) / chunkSizeWorld);
        int maxChunkX = (int)MathF.Floor((position.X + searchRadius) / chunkSizeWorld);
        int minChunkY = (int)MathF.Floor((position.Y - searchRadius) / chunkSizeWorld);
        int maxChunkY = (int)MathF.Floor((position.Y + searchRadius) / chunkSizeWorld);

        for (int cy = minChunkY; cy <= maxChunkY; cy++)
        {
            for (int cx = minChunkX; cx <= maxChunkX; cx++)
            {
                if (!_world.TryGetChunk(cx, cy, out Chunk2D? chunk) || chunk == null)
                {
                    continue;
                }

                for (int i = 0; i < chunk.SolidProps.Count; i++)
                {
                    MapProp prop = chunk.SolidProps[i];
                    if (!prop.HasCollision)
                    {
                        continue;
                    }

                    Vector2 propPos = prop.CollisionCenter;
                    float minDist = prop.CollisionRadius + radius;
                    Vector2 diff = position - propPos;
                    if (MathF.Abs(diff.X) >= minDist || MathF.Abs(diff.Y) >= minDist)
                    {
                        continue;
                    }

                    float distSq = diff.LengthSquared();

                    if (distSq < minDist * minDist)
                    {
                        collided = true;
                        if (distSq > 0.0001f)
                        {
                            float dist = MathF.Sqrt(distSq);
                            Vector2 normal = diff / dist;
                            float penetration = minDist - dist;
                            position += normal * penetration;
                            pushNormal += normal;
                        }
                        else
                        {
                            Vector2 normal = new(1f, 0f);
                            position += normal * minDist;
                            pushNormal += normal;
                        }
                    }
                }
            }
        }

        // 3. Resolve continuous collision against constructed building structures (walls, closed doors, pillars, furniture)
        if (_world.Buildings.ResolveCollision(ref position, radius, _tileSize, out Vector2 buildingPushNormal))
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
    /// Performs zero-allocation AABB collision resolution against terrain, cliffs, props, landmarks, and buildings.
    /// </summary>
    public bool ResolveAabb(ref Vector2 position, in Aabb2D localBox, out Vector2 pushNormal)
    {
        pushNormal = Vector2.Zero;
        bool collided = false;

        Aabb2D worldBox = localBox.Offset(position);
        int minTileX = (int)MathF.Floor(worldBox.Min.X / _tileSize);
        int maxTileX = (int)MathF.Floor(worldBox.Max.X / _tileSize);
        int minTileY = (int)MathF.Floor(worldBox.Min.Y / _tileSize);
        int maxTileY = (int)MathF.Floor(worldBox.Max.Y / _tileSize);

        Vector2 boxCenter = worldBox.Center;
        int currentTileX = (int)MathF.Floor(boxCenter.X / _tileSize);
        int currentTileY = (int)MathF.Floor(boxCenter.Y / _tileSize);
        bool currentHasDeck = _world.IsBridgeAtWorld(currentTileX, currentTileY);

        for (int ty = minTileY; ty <= maxTileY; ty++)
        {
            for (int tx = minTileX; tx <= maxTileX; tx++)
            {
                MapTile tile = _world.PeekTileAtWorld(tx, ty);
                bool hasDeck = _world.IsBridgeAtWorld(tx, ty);
                bool isImpassable = !hasDeck && tile.IsSolid;

                if (!isImpassable && !hasDeck && !currentHasDeck && (tx != currentTileX || ty != currentTileY))
                {
                    if (!_world.NavGrid.CanTraverse(currentTileX, currentTileY, tx, ty))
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
                Aabb2D tileBox = new(new Vector2(tileMinX, tileMinY), new Vector2(tileMinX + _tileSize, tileMinY + _tileSize));
                if (EntitySeparation.ResolveStaticAabb(ref position, in localBox, in tileBox, ref pushNormal))
                {
                    collided = true;
                }
            }
        }

        worldBox = localBox.Offset(position);
        float chunkSizeWorld = Chunk2D.Size * _tileSize;
        int minChunkX = (int)MathF.Floor((worldBox.Min.X - 48f) / chunkSizeWorld);
        int maxChunkX = (int)MathF.Floor((worldBox.Max.X + 48f) / chunkSizeWorld);
        int minChunkY = (int)MathF.Floor((worldBox.Min.Y - 48f) / chunkSizeWorld);
        int maxChunkY = (int)MathF.Floor((worldBox.Max.Y + 48f) / chunkSizeWorld);

        for (int cy = minChunkY; cy <= maxChunkY; cy++)
        {
            for (int cx = minChunkX; cx <= maxChunkX; cx++)
            {
                if (!_world.TryGetChunk(cx, cy, out Chunk2D? chunk) || chunk is null)
                {
                    continue;
                }

                for (int i = 0; i < chunk.SolidProps.Count; i++)
                {
                    MapProp prop = chunk.SolidProps[i];
                    if (!prop.HasCollision)
                    {
                        continue;
                    }

                    Vector2 propCenter = prop.CollisionCenter;
                    float propRadius = prop.CollisionRadius;
                    if (propCenter.X + propRadius < worldBox.Min.X || propCenter.X - propRadius > worldBox.Max.X ||
                        propCenter.Y + propRadius < worldBox.Min.Y || propCenter.Y - propRadius > worldBox.Max.Y)
                    {
                        continue;
                    }

                    if (EntitySeparation.ResolveStaticAabbVsCircle(
                        ref position,
                        in localBox,
                        propCenter,
                        propRadius,
                        ref pushNormal))
                    {
                        collided = true;
                    }
                }
            }
        }

        if (_world.Buildings.ResolveAabbCollision(ref position, in localBox, _tileSize, out Vector2 buildingPushNormal))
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
    /// Casts a ray against solid terrain tiles, cliffs, constructed buildings, and resident natural props.
    /// Allocation-free on the hot path.
    /// </summary>
    /// <param name="ray">The 2D testing ray.</param>
    /// <param name="hit">Output hit information if an obstacle was intersected.</param>
    /// <returns><see langword="true"/> if an obstacle was hit; otherwise, <see langword="false"/>.</returns>
    public bool Raycast(in Ray2D ray, out RaycastHit2D hit)
    {
        float maxDist = float.IsInfinity(ray.MaxDistance) ? (128f * _tileSize) : MathF.Min(ray.MaxDistance, 512f * _tileSize);
        if (maxDist <= 0f)
        {
            hit = RaycastHit2D.None;
            return false;
        }

        Ray2D boundedRay = new(ray.Origin, ray.Direction, maxDist);
        bool found = false;
        RaycastHit2D bestHit = RaycastHit2D.None;
        float bestDist = maxDist;

        // 1. 2D DDA traversal across tiles (terrain, cliff barriers, constructed buildings)
        int tx = (int)MathF.Floor(boundedRay.Origin.X / _tileSize);
        int ty = (int)MathF.Floor(boundedRay.Origin.Y / _tileSize);
        int prevTx = tx;
        int prevTy = ty;

        int stepX = boundedRay.Direction.X > 0f ? 1 : (boundedRay.Direction.X < 0f ? -1 : 0);
        int stepY = boundedRay.Direction.Y > 0f ? 1 : (boundedRay.Direction.Y < 0f ? -1 : 0);

        float tDeltaX = stepX != 0 ? _tileSize / MathF.Abs(boundedRay.Direction.X) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? _tileSize / MathF.Abs(boundedRay.Direction.Y) : float.PositiveInfinity;

        float nextBoundaryX = (tx + (stepX > 0 ? 1 : 0)) * _tileSize;
        float nextBoundaryY = (ty + (stepY > 0 ? 1 : 0)) * _tileSize;

        float tMaxX = stepX != 0 ? (nextBoundaryX - boundedRay.Origin.X) / boundedRay.Direction.X : float.PositiveInfinity;
        float tMaxY = stepY != 0 ? (nextBoundaryY - boundedRay.Origin.Y) / boundedRay.Direction.Y : float.PositiveInfinity;

        const int maxDdaSteps = 512;
        for (int step = 0; step < maxDdaSteps; step++)
        {
            bool blocked = _world.PeekTileAtWorld(tx, ty).IsSolid || _world.Buildings.IsSolidAt(tx, ty);
            if (!blocked && (tx != prevTx || ty != prevTy))
            {
                if (!_world.NavGrid.CanTraverse(prevTx, prevTy, tx, ty))
                {
                    blocked = true;
                }
            }

            if (blocked)
            {
                Aabb2D tileBox = new(
                    new Vector2(tx * _tileSize, ty * _tileSize),
                    new Vector2((tx + 1) * _tileSize, (ty + 1) * _tileSize));
                if (Raycaster2D.IntersectAabb(in boundedRay, in tileBox, out RaycastHit2D tileHit) && tileHit.Distance <= bestDist)
                {
                    bestHit = tileHit;
                    bestDist = tileHit.Distance;
                    found = true;
                }

                break;
            }

            prevTx = tx;
            prevTy = ty;

            if (tMaxX < tMaxY)
            {
                if (tMaxX > bestDist)
                {
                    break;
                }

                tx += stepX;
                tMaxX += tDeltaX;
            }
            else
            {
                if (tMaxY > bestDist)
                {
                    break;
                }

                ty += stepY;
                tMaxY += tDeltaY;
            }
        }

        // 2. Resident chunk solid props along the ray bounding box
        Vector2 rayEnd = boundedRay.GetPoint(bestDist);
        float minWorldX = MathF.Min(boundedRay.Origin.X, rayEnd.X) - 48f;
        float maxWorldX = MathF.Max(boundedRay.Origin.X, rayEnd.X) + 48f;
        float minWorldY = MathF.Min(boundedRay.Origin.Y, rayEnd.Y) - 48f;
        float maxWorldY = MathF.Max(boundedRay.Origin.Y, rayEnd.Y) + 48f;

        float chunkSizeWorld = Chunk2D.Size * _tileSize;
        int minChunkX = (int)MathF.Floor(minWorldX / chunkSizeWorld);
        int maxChunkX = (int)MathF.Floor(maxWorldX / chunkSizeWorld);
        int minChunkY = (int)MathF.Floor(minWorldY / chunkSizeWorld);
        int maxChunkY = (int)MathF.Floor(maxWorldY / chunkSizeWorld);

        for (int cy = minChunkY; cy <= maxChunkY; cy++)
        {
            for (int cx = minChunkX; cx <= maxChunkX; cx++)
            {
                if (!_world.TryGetChunk(cx, cy, out Chunk2D? chunk) || chunk is null)
                {
                    continue;
                }

                for (int i = 0; i < chunk.SolidProps.Count; i++)
                {
                    MapProp prop = chunk.SolidProps[i];
                    if (!prop.HasCollision)
                    {
                        continue;
                    }

                    Vector2 propCenter = prop.CollisionCenter;
                    float propRadius = prop.CollisionRadius;
                    if (propCenter.X + propRadius < minWorldX || propCenter.X - propRadius > maxWorldX ||
                        propCenter.Y + propRadius < minWorldY || propCenter.Y - propRadius > maxWorldY)
                    {
                        continue;
                    }

                    Circle2D propCircle = new(propCenter, propRadius);
                    if (Raycaster2D.IntersectCircle(in boundedRay, in propCircle, out RaycastHit2D propHit) && propHit.Distance < bestDist)
                    {
                        bestHit = propHit;
                        bestDist = propHit.Distance;
                        found = true;
                    }
                }
            }
        }

        hit = bestHit;
        return found;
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
        if (tileHeight == 0)
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        byte southHeight = _world.PeekTileAtWorld(tx, ty + 1).HeightLevel;
        if (southHeight >= tileHeight)
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        byte northHeight = _world.PeekTileAtWorld(tx, ty - 1).HeightLevel;
        if (northHeight != tileHeight)
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        byte eastHeight = _world.PeekTileAtWorld(tx + 1, ty).HeightLevel;
        byte westHeight = _world.PeekTileAtWorld(tx - 1, ty).HeightLevel;
        bool eastDrop = eastHeight < tileHeight;
        bool westDrop = westHeight < tileHeight;
        if (eastDrop == westDrop)
        {
            side = ChamferSide.None;
            lowerHeight = 0;
            return false;
        }

        side = eastDrop ? ChamferSide.Southeast : ChamferSide.Southwest;
        byte sideHeight = eastDrop ? eastHeight : westHeight;
        lowerHeight = Math.Max(southHeight, sideHeight);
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

        Vector2 closest = ClosestPointOnSegment(position, t0, t1);
        float bestDistSq = (position - closest).LengthSquared();

        Vector2 c1 = ClosestPointOnSegment(position, t1, t2);
        float d1Sq = (position - c1).LengthSquared();
        if (d1Sq < bestDistSq)
        {
            bestDistSq = d1Sq;
            closest = c1;
        }

        Vector2 c2 = ClosestPointOnSegment(position, t2, t0);
        float d2Sq = (position - c2).LengthSquared();
        if (d2Sq < bestDistSq)
        {
            bestDistSq = d2Sq;
            closest = c2;
        }

        if (bestDistSq >= radius * radius)
        {
            return false;
        }

        Vector2 diff = position - closest;
        if (bestDistSq > 0.0001f)
        {
            float dist = MathF.Sqrt(bestDistSq);
            Vector2 normal = diff / dist;
            position += normal * (radius - dist);
            pushNormal += normal;
        }
        else
        {
            position += diagNormal * radius;
            pushNormal += diagNormal;
        }

        return true;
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

        float closestX = Math.Clamp(position.X, minX, maxX);
        float closestY = Math.Clamp(position.Y, minY, maxY);
        Vector2 diff = position - new Vector2(closestX, closestY);
        float distSq = diff.LengthSquared();
        if (distSq >= radius * radius)
        {
            return false;
        }

        if (distSq > 0.0001f)
        {
            float dist = MathF.Sqrt(distSq);
            Vector2 normal = diff / dist;
            position += normal * (radius - dist);
            pushNormal += normal;
        }
        else
        {
            Vector2 normal = new(0f, -1f);
            position += normal * radius;
            pushNormal += normal;
        }

        return true;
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

        Vector2 closest = ClosestPointOnSegment(position, p0, p1);
        float bestDistSq = (position - closest).LengthSquared();

        Vector2 c1 = ClosestPointOnSegment(position, p1, p2);
        float d1Sq = (position - c1).LengthSquared();
        if (d1Sq < bestDistSq)
        {
            bestDistSq = d1Sq;
            closest = c1;
        }

        Vector2 c2 = ClosestPointOnSegment(position, p2, p3);
        float d2Sq = (position - c2).LengthSquared();
        if (d2Sq < bestDistSq)
        {
            bestDistSq = d2Sq;
            closest = c2;
        }

        Vector2 c3 = ClosestPointOnSegment(position, p3, p0);
        float d3Sq = (position - c3).LengthSquared();
        if (d3Sq < bestDistSq)
        {
            bestDistSq = d3Sq;
            closest = c3;
        }

        if (bestDistSq >= radius * radius)
        {
            return false;
        }

        Vector2 diff = position - closest;
        if (bestDistSq > 0.0001f)
        {
            float dist = MathF.Sqrt(bestDistSq);
            Vector2 normal = diff / dist;
            position += normal * (radius - dist);
            pushNormal += normal;
        }
        else
        {
            position += lipNormal * radius;
            pushNormal += lipNormal;
        }

        return true;
    }

    private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 1e-6f)
        {
            return a;
        }

        float t = Math.Clamp(Vector2.Dot(point - a, ab) / lenSq, 0f, 1f);
        return a + (ab * t);
    }
}
