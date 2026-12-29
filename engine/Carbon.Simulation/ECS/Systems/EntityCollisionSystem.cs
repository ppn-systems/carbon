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
/// Resolves entity-to-entity physical collisions (circles) using the spatial hash grid broadphase.
/// Hot path zero heap allocation using stack scratch buffers.
/// </summary>
public static class EntityCollisionSystem
{
    private const int MaxQueryBuffer = 256;

    /// <summary>
    /// Synchronizes entity positions into the spatial hash grid, resolves solid collisions (circles),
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

        Pass pass = new(entities, spatialGrid, markDirty, worldPhysics);
        pass.SyncGrid();

        int[]? rented = spatialGrid.EntityCount > MaxQueryBuffer
            ? ArrayPool<int>.Shared.Rent(spatialGrid.EntityCount)
            : null;
        try
        {
            pass.SeparateAll(rented is not null ? rented : stackalloc int[MaxQueryBuffer]);
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<int>.Shared.Return(rented);
            }
        }
    }

    // What one update works on.
    private readonly ref struct Pass(
        EntityRegistry entities,
        SpatialHashGrid2D grid,
        Action<Entity, EntityDirtyMask>? markDirty,
        IWorldPhysics2D? worldPhysics)
    {
        private readonly ComponentPool<Collider2D> _colliders = entities.GetPool<Collider2D>();
        private readonly ComponentPool<Transform2D> _transforms = entities.GetPool<Transform2D>();
        private readonly ComponentPool<Dormant> _resting = entities.GetPool<Dormant>();

        /// <summary>Puts every body into the cells it stands in now.</summary>
        public void SyncGrid()
        {
            ReadOnlySpan<int> slots = _colliders.EntitySlots;
            ReadOnlySpan<Collider2D> colliders = _colliders.AsSpan();
            for (int i = 0; i < slots.Length; i++)
            {
                if (colliders[i].Kind != ColliderKind.None && this.TakesPart(slots[i]))
                {
                    this.SyncBounds(slots[i], in colliders[i], _transforms.Get(slots[i]).Position);
                }
            }
        }

        /// <summary>Pushes apart every pair of solid bodies that overlap, in slot order.</summary>
        public void SeparateAll(Span<int> nearby)
        {
            ReadOnlySpan<int> slots = _colliders.EntitySlots;
            ReadOnlySpan<Collider2D> colliders = _colliders.AsSpan();
            for (int i = 0; i < slots.Length; i++)
            {
                Collider2D collider = colliders[i];
                if (collider.IsSolid && !collider.IsNoClip && this.TakesPart(slots[i]))
                {
                    this.SeparateFromNeighbours(slots[i], in collider, nearby);
                }
            }
        }

        private void SeparateFromNeighbours(int slot, in Collider2D collider, Span<int> nearby)
        {
            Entity entity = entities.GetEntity(slot);
            if (!entity.IsValid)
            {
                return;
            }

            ref Transform2D transform = ref _transforms.Get(slot);
            Aabb2D bounds = Collider2DMath.GetWorldAabb(in collider, transform.Position);
            CellCoord min = grid.WorldToCell(bounds.Min);
            CellCoord max = grid.WorldToCell(bounds.Max);
            grid.QueryRegion(new CellCoord(min.X - 1, min.Y - 1), new CellCoord(max.X + 1, max.Y + 1), nearby, out int count);

            foreach (int otherSlot in nearby[..count])
            {
                // Each pair is met twice, and is settled when the lower slot meets the higher.
                if (slot >= otherSlot || !this.TakesPart(otherSlot) || !_colliders.TryGet(otherSlot, out Collider2D otherCollider))
                {
                    continue;
                }

                Entity other = entities.GetEntity(otherSlot);
                if (other.IsValid && Collider2DMath.Collide(in collider, in otherCollider))
                {
                    Body here = new(entity, slot, collider);
                    Body there = new(other, otherSlot, otherCollider);
                    this.Separate(in here, ref transform, in there, ref _transforms.Get(otherSlot));
                }
            }
        }

        private void Separate(in Body a, ref Transform2D transformA, in Body b, ref Transform2D transformB)
        {
            Vector2 positionA = transformA.Position;
            Vector2 positionB = transformB.Position;
            if (!EntitySeparation.ResolveCircleOverlap(ref positionA, ref positionB, a.Collider.Radius, b.Collider.Radius, separationRatio: 0.5f))
            {
                return;
            }

            if (worldPhysics is not null)
            {
                // Movement kept both out of the walls; separation must not push them back in (DET-3).
                _ = Collider2DMath.ResolveAgainst(in a.Collider, worldPhysics, ref positionA, out _);
                _ = Collider2DMath.ResolveAgainst(in b.Collider, worldPhysics, ref positionB, out _);
            }

            transformA.Position = positionA;
            transformB.Position = positionB;
            this.SyncBounds(a.Slot, in a.Collider, positionA);
            this.SyncBounds(b.Slot, in b.Collider, positionB);
            markDirty?.Invoke(a.Entity, EntityDirtyMask.Transform);
            markDirty?.Invoke(b.Entity, EntityDirtyMask.Transform);
        }

        private bool TakesPart(int slot) => !_resting.Has(slot) && _transforms.Has(slot);

        private void SyncBounds(int slot, in Collider2D collider, Vector2 position)
        {
            Aabb2D bounds = Collider2DMath.GetWorldAabb(in collider, position);
            _ = grid.Update(slot, in bounds);
        }
    }

    private readonly struct Body(Entity entity, int slot, Collider2D collider)
    {
        public readonly Entity Entity = entity;
        public readonly int Slot = slot;
        public readonly Collider2D Collider = collider;
    }
}
