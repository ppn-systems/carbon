// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Data;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Walks a ray over the tiles it crosses, up to the first the barrier closes, and tests it against the trunks of loaded
/// chunks. Reads the world without generating chunks.
/// </summary>
internal sealed class WorldRaycast
{
    private const int MaxSteps = 512;

    // How near two crossings lie, as a part of a tile, to be one corner.
    private const float CornerPart = 1e-4f;

    private readonly ChunkStreamer _chunks;
    private readonly float _tileSize;

    public WorldRaycast(ChunkStreamer chunks, float tileSize)
    {
        _chunks = chunks;
        _tileSize = tileSize;
    }

    /// <summary>Gets the first thing a ray hits. Allocation-free.</summary>
    /// <param name="ray">The ray; an endless one is followed for 128 tiles, a long one for 512.</param>
    /// <param name="hit">Where it hit.</param>
    /// <param name="barrier">Which tiles end it.</param>
    public bool Cast<TBarrier>(in Ray2D ray, TBarrier barrier, out RaycastHit2D hit)
        where TBarrier : struct, IRayBarrier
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
        bool found = this.CastTiles(in bounded, barrier, ref hit, ref bestDist);
        found |= this.CastTrunks(in bounded, ref hit, ref bestDist);
        return found;
    }

    /// <summary>Gets whether the barrier closes a tile the ray crosses before its end. No trunk counts. Allocation-free.</summary>
    public bool IsClosed<TBarrier>(in Ray2D ray, TBarrier barrier)
        where TBarrier : struct, IRayBarrier
    {
        RaycastHit2D hit = RaycastHit2D.None;
        float farthest = ray.MaxDistance;
        return this.CastTiles(in ray, barrier, ref hit, ref farthest);
    }

    // A walk over the tiles the ray crosses, up to the first that blocks.
    private bool CastTiles<TBarrier>(in Ray2D ray, TBarrier barrier, ref RaycastHit2D bestHit, ref float bestDist)
        where TBarrier : struct, IRayBarrier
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

        // Where the walk came into the tile it asks about, and through which face.
        float entered = 0f;
        Vector2 face = -ray.Direction;

        for (int step = 0; step < MaxSteps; step++)
        {
            if (barrier.Closes(prevTx, prevTy, tx, ty))
            {
                bestHit = this.HitOn(in ray, tx, ty, entered, face, bestDist);
                bestDist = bestHit.Distance;
                return true;
            }

            prevTx = tx;
            prevTy = ty;

            // Through a corner the walk takes the row's side first; a hand takes it only when that one is open.
            bool byColumn = TBarrier.PassesCorners && stepX != 0 && stepY != 0 && MathF.Abs(tMaxX - tMaxY) <= _tileSize * CornerPart &&
                !IsOpenRound(barrier, (tx, ty), (tx, ty + stepY), (tx + stepX, ty + stepY));
            if (tMaxX < tMaxY || byColumn)
            {
                if (tMaxX > bestDist)
                {
                    break;
                }

                tx += stepX;
                entered = tMaxX;
                face = new Vector2(-stepX, 0f);
                tMaxX += tDeltaX;
            }
            else
            {
                if (tMaxY > bestDist)
                {
                    break;
                }

                ty += stepY;
                entered = tMaxY;
                face = new Vector2(0f, -stepY);
                tMaxY += tDeltaY;
            }
        }

        return false;
    }

    private static bool IsOpenRound<TBarrier>(TBarrier barrier, (int X, int Y) from, (int X, int Y) beside, (int X, int Y) to)
        where TBarrier : struct, IRayBarrier =>
        !barrier.Closes(from.X, from.Y, beside.X, beside.Y) && !barrier.Closes(beside.X, beside.Y, to.X, to.Y);

    // The exact test of the tile's box, and where that misses by rounding, the point at which the walk entered it.
    private RaycastHit2D HitOn(in Ray2D ray, int tx, int ty, float entered, Vector2 face, float farthest)
    {
        Aabb2D tileBox = new(
            new Vector2(tx * _tileSize, ty * _tileSize),
            new Vector2((tx + 1) * _tileSize, (ty + 1) * _tileSize));
        return Raycaster2D.IntersectAabb(in ray, in tileBox, out RaycastHit2D hit) && hit.Distance <= farthest
            ? hit
            : new RaycastHit2D(true, entered, ray.GetPoint(entered), face);
    }

    private bool CastTrunks(in Ray2D ray, ref RaycastHit2D bestHit, ref float bestDist)
    {
        bool found = false;
        Vector2 end = ray.GetPoint(bestDist);
        float minX = MathF.Min(ray.Origin.X, end.X) - NearbyTrunks.Margin;
        float maxX = MathF.Max(ray.Origin.X, end.X) + NearbyTrunks.Margin;
        float minY = MathF.Min(ray.Origin.Y, end.Y) - NearbyTrunks.Margin;
        float maxY = MathF.Max(ray.Origin.Y, end.Y) + NearbyTrunks.Margin;
        NearbyTrunks near = new(_chunks, _tileSize, new Vector2(minX, minY), new Vector2(maxX, maxY));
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
