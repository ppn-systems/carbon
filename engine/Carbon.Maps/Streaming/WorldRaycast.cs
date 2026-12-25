// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.Maps.Data;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Casts a ray against what would stop a walker: solid tiles, steps in height, built structures and the trunks of loaded
/// chunks. Reads the world without generating chunks.
/// </summary>
internal sealed class WorldRaycast
{
    private const int MaxSteps = 512;

    private readonly ChunkWorld2D _world;
    private readonly float _tileSize;

    public WorldRaycast(ChunkWorld2D world)
    {
        _world = world;
        _tileSize = world.TileSize;
    }

    /// <summary>Gets the first thing a ray hits. Allocation-free.</summary>
    /// <param name="ray">The ray; an endless one is followed for 128 tiles, a long one for 512.</param>
    /// <param name="hit">Where it hit.</param>
    public bool Cast(in Ray2D ray, out RaycastHit2D hit)
    {
        float maxDist = float.IsInfinity(ray.MaxDistance) ? (128f * _tileSize) : MathF.Min(ray.MaxDistance, 512f * _tileSize);
        if (maxDist <= 0f)
        {
            hit = RaycastHit2D.None;
            return false;
        }

        Ray2D bounded = new(ray.Origin, ray.Direction, maxDist);
        hit = RaycastHit2D.None;
        float bestDist = maxDist;
        bool found = this.CastTiles(in bounded, ref hit, ref bestDist);
        found |= this.CastTrunks(in bounded, ref hit, ref bestDist);
        return found;
    }

    // A walk over the tiles the ray crosses, up to the first that blocks.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool CastTiles(in Ray2D ray, ref RaycastHit2D bestHit, ref float bestDist)
    {
        int tx = (int)MathF.Floor(ray.Origin.X / _tileSize);
        int ty = (int)MathF.Floor(ray.Origin.Y / _tileSize);
        int prevTx = tx;
        int prevTy = ty;

        int stepX = ray.Direction.X > 0f ? 1 : (ray.Direction.X < 0f ? -1 : 0);
        int stepY = ray.Direction.Y > 0f ? 1 : (ray.Direction.Y < 0f ? -1 : 0);

        float tDeltaX = stepX != 0 ? _tileSize / MathF.Abs(ray.Direction.X) : float.PositiveInfinity;
        float tDeltaY = stepY != 0 ? _tileSize / MathF.Abs(ray.Direction.Y) : float.PositiveInfinity;

        float nextBoundaryX = (tx + (stepX > 0 ? 1 : 0)) * _tileSize;
        float nextBoundaryY = (ty + (stepY > 0 ? 1 : 0)) * _tileSize;

        float tMaxX = stepX != 0 ? (nextBoundaryX - ray.Origin.X) / ray.Direction.X : float.PositiveInfinity;
        float tMaxY = stepY != 0 ? (nextBoundaryY - ray.Origin.Y) / ray.Direction.Y : float.PositiveInfinity;

        for (int step = 0; step < MaxSteps; step++)
        {
            bool blocked = _world.PeekTileAtWorld(tx, ty).IsSolid || _world.Buildings.IsSolidAt(tx, ty) ||
                ((tx != prevTx || ty != prevTy) && !_world.NavGrid.CanTraverse(prevTx, prevTy, tx, ty));
            if (blocked)
            {
                Aabb2D tileBox = new(
                    new Vector2(tx * _tileSize, ty * _tileSize),
                    new Vector2((tx + 1) * _tileSize, (ty + 1) * _tileSize));
                if (Raycaster2D.IntersectAabb(in ray, in tileBox, out RaycastHit2D tileHit) && tileHit.Distance <= bestDist)
                {
                    bestHit = tileHit;
                    bestDist = tileHit.Distance;
                    return true;
                }

                return false;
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

        return false;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool CastTrunks(in Ray2D ray, ref RaycastHit2D bestHit, ref float bestDist)
    {
        bool found = false;
        Vector2 end = ray.GetPoint(bestDist);
        float minX = MathF.Min(ray.Origin.X, end.X) - NearbyTrunks.Margin;
        float maxX = MathF.Max(ray.Origin.X, end.X) + NearbyTrunks.Margin;
        float minY = MathF.Min(ray.Origin.Y, end.Y) - NearbyTrunks.Margin;
        float maxY = MathF.Max(ray.Origin.Y, end.Y) + NearbyTrunks.Margin;
        NearbyTrunks near = new(_world, new Vector2(minX, minY), new Vector2(maxX, maxY));
        while (near.TryNext(out ReadOnlySpan<PropCircle> trunks))
        {
            for (int i = 0; i < trunks.Length; i++)
            {
                (Vector2 centre, float radius) = trunks[i];
                if (centre.X + radius < minX || centre.X - radius > maxX ||
                    centre.Y + radius < minY || centre.Y - radius > maxY)
                {
                    continue;
                }

                Circle2D circle = new(centre, radius);
                if (Raycaster2D.IntersectCircle(in ray, in circle, out RaycastHit2D trunkHit) && trunkHit.Distance < bestDist)
                {
                    bestHit = trunkHit;
                    bestDist = trunkHit.Distance;
                    found = true;
                }
            }
        }

        return found;
    }
}
