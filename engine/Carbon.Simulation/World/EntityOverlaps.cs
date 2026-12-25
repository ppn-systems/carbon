// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using Carbon.Physics.Contacts;
using Carbon.Physics.Narrowphase;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;

namespace Carbon.Simulation.World;

/// <summary>
/// Which entities' colliders overlap an area: the grid gives the candidates and their colliders decide.
/// </summary>
public sealed class EntityOverlaps
{
    private const int MaxSpatialScratch = 512;

    private readonly EntityRegistry _entities;
    private readonly SpatialHashGrid2D _grid;

    internal EntityOverlaps(EntityRegistry entities, SpatialHashGrid2D grid)
    {
        _entities = entities;
        _grid = grid;
    }

    /// <summary>
    /// Finds all entities whose colliders overlap a world-space circle. Zero heap allocation.
    /// </summary>
    /// <param name="center">Circle center in world coordinates.</param>
    /// <param name="radius">Search circle radius in world units.</param>
    /// <param name="results">
    /// Caller-supplied span receiving overlapping entity handles. When more entities overlap than it holds, it keeps
    /// those nearest to <paramref name="center"/> (by entity position), in no particular order.
    /// </param>
    /// <param name="count">Total number of overlapping entities written.</param>
    /// <param name="layerMask">Collider layer bitmask filter.</param>
    /// <param name="includeTriggers">Whether trigger colliders are included.</param>
    public void Circle(
        Vector2 center,
        float radius,
        Span<Entity> results,
        out int count,
        uint layerMask = uint.MaxValue,
        bool includeTriggers = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);

        count = 0;
        if (results.IsEmpty)
        {
            return;
        }

        float queryRadius = radius + _grid.CellSize;
        Span<int> candidates = stackalloc int[MaxSpatialScratch];
        _grid.QueryRadius(center, queryRadius, candidates, out int candidateCount);
        if (candidateCount < candidates.Length)
        {
            count = this.CollectNearestOverlaps(center, radius, candidates[..candidateCount], results, layerMask, includeTriggers);
            return;
        }

        // HP-11: the scratch filled, so the query was clipped and an overlap could be one never tested. Query again into
        // a pooled buffer that holds every entity of the grid.
        int[] rented = ArrayPool<int>.Shared.Rent(_grid.EntityCount);
        try
        {
            _grid.QueryRadius(center, queryRadius, rented, out candidateCount);
            count = this.CollectNearestOverlaps(center, radius, rented.AsSpan(0, candidateCount), results, layerMask, includeTriggers);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(rented);
        }
    }

    // Writes the overlapping candidates, in grid order while they fit. Once results is full, a nearer overlap (by distance
    // from the centre to the entity's position) replaces the farthest kept, so the nearest always stay in (HP-11).
    private int CollectNearestOverlaps(
        Vector2 center,
        float radius,
        ReadOnlySpan<int> candidates,
        Span<Entity> results,
        uint layerMask,
        bool includeTriggers)
    {
        int count = 0;
        Circle2D queryCircle = new(center, radius);
        for (int i = 0; i < candidates.Length; i++)
        {
            Entity candidate = _entities.GetEntity(candidates[i]);
            if (!candidate.IsValid || !_entities.HasTransform(candidate) || !_entities.HasCollider(candidate))
            {
                continue;
            }

            ref readonly Collider2D col = ref _entities.GetCollider(candidate);
            if (col.Kind == ColliderKind.None || (!includeTriggers && col.IsTrigger) || (col.Layer & layerMask) == 0)
            {
                continue;
            }

            Vector2 pos = _entities.GetTransform(candidate).Position;
            bool overlaps = col.Kind == ColliderKind.Circle
                ? CollisionDetector.TestCircleCircle(in queryCircle, new Circle2D(pos, col.Radius), out CollisionContact c) && c.HasCollision
                : CollisionDetector.TestCircleAabb(in queryCircle, col.Box.Offset(pos), out c) && c.HasCollision;

            if (!overlaps)
            {
                continue;
            }

            if (count < results.Length)
            {
                results[count++] = candidate;
                continue;
            }

            int farthest = 0;
            float farthestSq = Vector2.DistanceSquared(center, _entities.GetTransform(results[0]).Position);
            for (int k = 1; k < results.Length; k++)
            {
                float dSq = Vector2.DistanceSquared(center, _entities.GetTransform(results[k]).Position);
                if (dSq > farthestSq)
                {
                    farthest = k;
                    farthestSq = dSq;
                }
            }

            if (Vector2.DistanceSquared(center, pos) < farthestSq)
            {
                results[farthest] = candidate;
            }
        }

        return count;
    }
}
