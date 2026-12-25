// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Separation;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;

namespace Carbon.Simulation.ECS.Systems;

/// <summary>
/// Resolves entity-to-entity physical collisions (Circle and AABB) using the spatial hash grid broadphase.
/// Hot path zero heap allocation using stack scratch buffers.
/// </summary>
public static class EntityCollisionSystem
{
    private const int MaxQueryBuffer = 256;

    /// <summary>
    /// Synchronizes entity positions into the spatial hash grid, resolves solid collisions (Circle and AABB),
    /// and marks moved entities dirty. Trigger colliders push nobody.
    /// </summary>
    /// <param name="entities">The entity manager.</param>
    /// <param name="spatialGrid">The spatial partitioning grid.</param>
    /// <param name="markDirty">Optional callback invoked when entity transforms change due to separation.</param>
    /// <param name="worldPhysics">
    /// World geometry the separated bodies are resolved against again (DET-3): movement has already kept them out of walls,
    /// and separation must not push them back in. <see langword="null"/> separates without world geometry.
    /// </param>
    public static void Update(
        EntityRegistry entities,
        SpatialHashGrid2D spatialGrid,
        Action<Entity, EntityDirtyMask>? markDirty = null,
        IWorldPhysics2D? worldPhysics = null)
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(spatialGrid);

        ComponentPool<Collider2D> colliders = entities.GetPool<Collider2D>();
        ComponentPool<Transform2D> transforms = entities.GetPool<Transform2D>();
        ReadOnlySpan<int> slots = colliders.EntitySlots;
        ReadOnlySpan<Collider2D> colSpan = colliders.AsSpan();
        ComponentPool<Dormant> resting = entities.GetPool<Dormant>();

        // Step 1: Synchronize multi-cell spatial grid bounds
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = slots[i];
            if (colSpan[i].Kind == ColliderKind.None || resting.Has(slot) || !transforms.Has(slot))
            {
                continue;
            }

            Aabb2D worldBounds = Collider2DMath.GetWorldAabb(in colSpan[i], transforms.Get(slot).Position);
            _ = spatialGrid.Update(slot, in worldBounds);
        }

        // Step 2: Broadphase & Narrowphase entity-to-entity resolution
        int[]? rentedBuffer = spatialGrid.EntityCount > MaxQueryBuffer
            ? ArrayPool<int>.Shared.Rent(spatialGrid.EntityCount)
            : null;
        try
        {
            Span<int> nearbyBuffer = rentedBuffer is not null
                ? rentedBuffer
                : stackalloc int[MaxQueryBuffer];

            for (int i = 0; i < slots.Length; i++)
            {
                int slotA = slots[i];
                Collider2D colA = colSpan[i];
                if (!colA.IsSolid || colA.IsNoClip || resting.Has(slotA) || !transforms.Has(slotA))
                {
                    continue;
                }

                Entity entityA = entities.GetEntity(slotA);
                if (!entityA.IsValid)
                {
                    continue;
                }

                ref Transform2D transA = ref transforms.Get(slotA);
                Aabb2D worldBoundsA = Collider2DMath.GetWorldAabb(in colA, transA.Position);
                CellCoord minCell = spatialGrid.WorldToCell(worldBoundsA.Min);
                CellCoord maxCell = spatialGrid.WorldToCell(worldBoundsA.Max);
                CellCoord queryMin = new(minCell.X - 1, minCell.Y - 1);
                CellCoord queryMax = new(maxCell.X + 1, maxCell.Y + 1);

                spatialGrid.QueryRegion(in queryMin, in queryMax, nearbyBuffer, out int nearbyCount);

                for (int k = 0; k < nearbyCount; k++)
                {
                    int otherId = nearbyBuffer[k];

                    // Avoid duplicate pairs and self-collision: only test when entityA.Id < otherId
                    if (slotA >= otherId || resting.Has(otherId) || !transforms.Has(otherId) || !colliders.TryGet(otherId, out Collider2D colB))
                    {
                        continue;
                    }

                    Entity entityB = entities.GetEntity(otherId);
                    if (!entityB.IsValid)
                    {
                        continue;
                    }

                    if (!Collider2DMath.Collide(in colA, in colB))
                    {
                        continue;
                    }

                    ref Transform2D transB = ref transforms.Get(otherId);

                    Vector2 posA = transA.Position;
                    Vector2 posB = transB.Position;

                    if (ResolveSolidOverlap(ref posA, in colA, ref posB, in colB))
                    {
                        if (worldPhysics is not null)
                        {
                            // Movement kept both out of the walls; separation must not push them back in (DET-3).
                            _ = Collider2DMath.ResolveAgainst(in colA, worldPhysics, ref posA, out _);
                            _ = Collider2DMath.ResolveAgainst(in colB, worldPhysics, ref posB, out _);
                        }

                        transA.Position = posA;
                        transB.Position = posB;

                        Aabb2D updatedBoundsA = Collider2DMath.GetWorldAabb(in colA, posA);
                        Aabb2D updatedBoundsB = Collider2DMath.GetWorldAabb(in colB, posB);
                        _ = spatialGrid.Update(slotA, in updatedBoundsA);
                        _ = spatialGrid.Update(otherId, in updatedBoundsB);

                        markDirty?.Invoke(entityA, EntityDirtyMask.Transform);
                        markDirty?.Invoke(entityB, EntityDirtyMask.Transform);
                    }
                }
            }
        }
        finally
        {
            if (rentedBuffer is not null)
            {
                ArrayPool<int>.Shared.Return(rentedBuffer);
            }
        }
    }

    private static bool ResolveSolidOverlap(ref Vector2 posA, in Collider2D colA, ref Vector2 posB, in Collider2D colB)
    {
        if (colA.Kind == ColliderKind.Circle && colB.Kind == ColliderKind.Circle)
        {
            return EntitySeparation.ResolveCircleOverlap(ref posA, ref posB, colA.Radius, colB.Radius, separationRatio: 0.5f);
        }

        if (colA.Kind == ColliderKind.Aabb && colB.Kind == ColliderKind.Aabb)
        {
            Aabb2D boxA = colA.Box;
            Aabb2D boxB = colB.Box;
            return EntitySeparation.ResolveAabbOverlap(ref posA, in boxA, ref posB, in boxB, separationRatio: 0.5f);
        }

        if (colA.Kind == ColliderKind.Circle && colB.Kind == ColliderKind.Aabb)
        {
            Aabb2D boxB = colB.Box;
            return EntitySeparation.ResolveCircleAabbOverlap(ref posA, colA.Radius, ref posB, in boxB, separationRatio: 0.5f);
        }

        Aabb2D boxAOnly = colA.Box;
        return EntitySeparation.ResolveCircleAabbOverlap(ref posB, colB.Radius, ref posA, in boxAOnly, separationRatio: 0.5f);
    }
}
