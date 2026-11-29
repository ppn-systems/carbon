// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Spatial;

namespace Carbon.Simulation.World;

/// <summary>
/// Allocation-free static obstacle and spatial-grid entity raycaster for <see cref="WorldSimulation"/>.
/// </summary>
internal sealed class WorldSimulationRaycaster
{
    private const int MaxSpatialScratch = 512;

    private readonly EntityRegistry _entities;
    private readonly SpatialHashGrid2D _spatialGrid;

    public WorldSimulationRaycaster(EntityRegistry entities, SpatialHashGrid2D spatialGrid)
    {
        _entities = entities;
        _spatialGrid = spatialGrid;
    }

    public static bool RaycastStatic(IWorldPhysics2D? physics, in Ray2D ray, out RaycastHit2D hit)
    {
        if (physics is not null && physics.Raycast(in ray, out hit))
        {
            return true;
        }

        hit = RaycastHit2D.None;
        return false;
    }

    public bool RaycastEntities(
        in Ray2D ray,
        out Entity hitEntity,
        out RaycastHit2D hit,
        uint layerMask,
        Entity ignoreEntity,
        bool includeTriggers)
    {
        float maxDist = float.IsInfinity(ray.MaxDistance) ? (_spatialGrid.CellSize * 128f) : ray.MaxDistance;
        if (maxDist <= 0f)
        {
            hitEntity = Entity.Null;
            hit = RaycastHit2D.None;
            return false;
        }

        Ray2D boundedRay = new(ray.Origin, ray.Direction, maxDist);
        Vector2 rayEnd = boundedRay.GetPoint(maxDist);
        Vector2 minWorld = Vector2.Min(boundedRay.Origin, rayEnd);
        Vector2 maxWorld = Vector2.Max(boundedRay.Origin, rayEnd);

        CellCoord minCell = _spatialGrid.WorldToCell(minWorld);
        CellCoord maxCell = _spatialGrid.WorldToCell(maxWorld);
        CellCoord expandedMin = new(minCell.X - 1, minCell.Y - 1);
        CellCoord expandedMax = new(maxCell.X + 1, maxCell.Y + 1);

        Span<int> candidates = stackalloc int[MaxSpatialScratch];
        _spatialGrid.QueryRegion(in expandedMin, in expandedMax, candidates, out int candidateCount);
        if (candidateCount < candidates.Length)
        {
            return this.NearestRayHit(in boundedRay, maxDist, candidates[..candidateCount], out hitEntity, out hit, layerMask, ignoreEntity, includeTriggers);
        }

        // HP-11: the scratch filled, so the query was clipped and the hit could be one never tested. Query again into a
        // pooled buffer that holds every entity of the grid.
        int[] rented = ArrayPool<int>.Shared.Rent(_spatialGrid.EntityCount);
        try
        {
            _spatialGrid.QueryRegion(in expandedMin, in expandedMax, rented, out candidateCount);
            return this.NearestRayHit(in boundedRay, maxDist, rented.AsSpan(0, candidateCount), out hitEntity, out hit, layerMask, ignoreEntity, includeTriggers);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(rented);
        }
    }

    public bool RaycastWorld(
        IWorldPhysics2D? physics,
        in Ray2D ray,
        out WorldRaycastHit result,
        uint layerMask,
        Entity ignoreEntity)
    {
        bool hitStatic = RaycastStatic(physics, in ray, out RaycastHit2D staticHit);
        float maxEntityDist = hitStatic ? staticHit.Distance : ray.MaxDistance;
        Ray2D entityRay = new(ray.Origin, ray.Direction, maxEntityDist);

        if (this.RaycastEntities(in entityRay, out Entity entity, out RaycastHit2D entityHit, layerMask, ignoreEntity, includeTriggers: false))
        {
            result = new WorldRaycastHit(true, entityHit.Distance, entityHit.Point, entityHit.Normal, entity);
            return true;
        }

        if (hitStatic)
        {
            result = new WorldRaycastHit(true, staticHit.Distance, staticHit.Point, staticHit.Normal, Entity.Null);
            return true;
        }

        result = WorldRaycastHit.None;
        return false;
    }

    private bool NearestRayHit(
        in Ray2D boundedRay,
        float maxDist,
        ReadOnlySpan<int> candidates,
        out Entity hitEntity,
        out RaycastHit2D hit,
        uint layerMask,
        Entity ignoreEntity,
        bool includeTriggers)
    {
        bool found = false;
        float bestDist = maxDist;
        hitEntity = Entity.Null;
        hit = RaycastHit2D.None;

        for (int i = 0; i < candidates.Length; i++)
        {
            Entity candidate = _entities.GetEntity(candidates[i]);
            if (!candidate.IsValid || candidate == ignoreEntity)
            {
                continue;
            }

            if (!_entities.HasTransform(candidate) || !_entities.HasCollider(candidate))
            {
                continue;
            }

            ref readonly Collider2D col = ref _entities.GetCollider(candidate);
            if (col.Kind == ColliderKind.None || (!includeTriggers && col.IsTrigger) || (col.Layer & layerMask) == 0)
            {
                continue;
            }

            Vector2 pos = _entities.GetTransform(candidate).Position;
            bool intersected = col.Kind == ColliderKind.Circle
                ? Raycaster2D.IntersectCircle(in boundedRay, new Circle2D(pos, col.Radius), out RaycastHit2D candidateHit)
                : Raycaster2D.IntersectAabb(in boundedRay, col.Box.Offset(pos), out candidateHit);

            if (intersected && candidateHit.Distance <= bestDist)
            {
                bestDist = candidateHit.Distance;
                hit = candidateHit;
                hitEntity = candidate;
                found = true;
            }
        }

        return found;
    }
}
