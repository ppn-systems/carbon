// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Raycast;
using Carbon.Physics.Shapes;
using Carbon.Simulation.Clock;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Events;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;

namespace Carbon.Simulation.World;

/// <summary>
/// Top-level deterministic world simulation coordinator.
/// Orchestrates the fixed-tick loop, thread-safe command queue, generic ECS storage, modular simulation systems,
/// tick events, spatial grid partitioning, render interpolation, network identity lookup, and continuous physics.
/// </summary>
public sealed class WorldSimulation
{
    private readonly FixedTickClock _clock;
    private readonly EntityRegistry _entities;
    private readonly SpatialHashGrid2D _spatialGrid;
    private readonly SimulationCommandQueue _commands;
    private readonly List<ISimulationSystem> _systems = new();
    private readonly Dictionary<ulong, Entity> _networkIdToEntity = new();
    private readonly Action<Entity, EntityDirtyMask> _markDirtyCallback;

    // Cached once: a method group passed per frame would allocate a new delegate on every Update.
    private readonly Action<FixedTickArgs> _tickCallback;

    private IWorldPhysics2D? _worldPhysics;

    /// <summary>
    /// Gets the fixed-tick simulation clock.
    /// </summary>
    public FixedTickClock Clock => _clock;

    /// <summary>
    /// Gets the entity manager tracking active entities and components.
    /// </summary>
    public EntityRegistry Entities => _entities;

    /// <summary>
    /// Gets the events published during the ticks of this world.
    /// </summary>
    public SimulationEvents Events { get; } = new();

    /// <summary>
    /// Gets the 2D spatial hash grid managing entity AoI and broadphase buckets.
    /// </summary>
    public SpatialHashGrid2D SpatialGrid => _spatialGrid;

    /// <summary>
    /// Gets the queries for the entities that overlap an area.
    /// </summary>
    public EntityOverlaps Overlaps { get; }

    /// <summary>
    /// Gets the transforms of the previous tick and the reads between it and the present one.
    /// </summary>
    public TransformHistory History { get; }

    /// <summary>
    /// Gets or sets the optional world physics provider for terrain speed scaling, continuous collision resolution,
    /// and static world raycasting.
    /// </summary>
    public IWorldPhysics2D? WorldPhysics
    {
        get => _worldPhysics;
        set => _worldPhysics = value;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldSimulation"/> class.
    /// </summary>
    /// <param name="tickRate">Fixed simulation frequency in Hertz (default 30).</param>
    /// <param name="cellSize">Spatial partitioning cell dimension in world units (default 32f).</param>
    public WorldSimulation(int tickRate = FixedTickClock.WorldTickRate, float cellSize = 32f)
    {
        _clock = new FixedTickClock(tickRate);
        _entities = new EntityRegistry();
        _spatialGrid = new SpatialHashGrid2D(cellSize);
        this.Overlaps = new EntityOverlaps(_entities, _spatialGrid);
        this.History = new TransformHistory(_entities, _clock);
        _markDirtyCallback = this.MarkDirty;
        _tickCallback = this.Tick;
        _commands = new SimulationCommandQueue(_entities, _spatialGrid, _markDirtyCallback);
    }

    /// <summary>
    /// Registers a modular simulation system to run during its declared <see cref="ISimulationSystem.Phase"/>.
    /// </summary>
    /// <param name="system">The system instance to register.</param>
    public void RegisterSystem(ISimulationSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);

        if (!_systems.Contains(system))
        {
            _systems.Add(system);
        }
    }

    /// <summary>
    /// Enqueues a simulation command from any thread to be executed sequentially at the start of the next fixed tick.
    /// </summary>
    /// <param name="command">The command to enqueue.</param>
    public void EnqueueCommand(in SimulationCommand command) => _commands.Enqueue(in command);

    /// <summary>
    /// Advances the simulation clock by the elapsed wall-clock time and executes all accumulated fixed ticks.
    /// Clears previous frame event buffers once before stepping ticks so consumers can read all frame events afterwards.
    /// </summary>
    /// <param name="elapsedSeconds">Elapsed wall-clock time in seconds since previous frame.</param>
    /// <returns>The number of fixed ticks evaluated.</returns>
    public int Update(double elapsedSeconds)
    {
        this.Events.ClearAll();
        return _clock.Advance(elapsedSeconds, _tickCallback);
    }

    /// <summary>
    /// Executes a single discrete, deterministic simulation tick step.
    /// </summary>
    /// <param name="args">Tick contextual timing parameters.</param>
    public void Tick(FixedTickArgs args)
    {
        IWorldPhysics2D? physics = _worldPhysics;

        // 0. Snapshot previous transforms before any movement or teleportation for smooth render interpolation
        this.History.Capture();

        // 1. Drain incoming thread-safe commands sequentially on the tick thread
        _commands.Drain(physics);

        // 2. Custom PreUpdate systems
        this.RunSystems(SimulationPhase.PreUpdate, args);

        // 3. Movement System: integrate velocity -> position with CCD sub-stepping against world physics
        MovementSystem.Update(_entities, args.DeltaTime, physics, _markDirtyCallback);

        // 3b. Jump System: advance airborne arcs, visual height, and collider jump flags
        JumpSystem.Update(_entities, args.DeltaTime, _markDirtyCallback);

        // 4. Custom Movement systems
        this.RunSystems(SimulationPhase.Movement, args);

        // 5. Collision & Spatial System: broadphase query and solid separation
        EntityCollisionSystem.Update(_entities, _spatialGrid, _markDirtyCallback, physics);

        // 6. Custom Physics & PostUpdate systems
        this.RunSystems(SimulationPhase.Physics, args);
        this.RunSystems(SimulationPhase.PostUpdate, args);
    }

    /// <summary>
    /// Casts a ray against the world's static obstacle terrain, props, and structures.
    /// </summary>
    /// <param name="ray">The 2D testing ray.</param>
    /// <param name="hit">Output hit information.</param>
    /// <returns><see langword="true"/> if an obstacle was hit; otherwise, <see langword="false"/>.</returns>
    public bool Raycast(in Ray2D ray, out RaycastHit2D hit)
    {
        if (_worldPhysics is not null && _worldPhysics.Raycast(in ray, out hit))
        {
            return true;
        }

        hit = RaycastHit2D.None;
        return false;
    }

    /// <summary>
    /// Spawns a physical circular entity in the simulation world.
    /// </summary>
    /// <param name="position">Starting world position.</param>
    /// <param name="radius">Collision radius.</param>
    /// <returns>A new <see cref="Entity"/> handle.</returns>
    public Entity SpawnEntity(Vector2 position, float radius = 0.5f)
    {
        Entity entity = _entities.CreateEntity();
        Transform2D transform = new(position);
        Collider2D collider = Collider2D.CreateCircle(radius);
        Aabb2D bounds = Collider2DMath.GetWorldAabb(in collider, position);
        _entities.SetTransform(entity, in transform);
        _entities.SetPreviousTransform(entity, new PreviousTransform2D(transform.Position, transform.Rotation));
        _entities.SetCollider(entity, in collider);
        _ = _spatialGrid.Update(entity.Id, in bounds);
        this.MarkDirty(entity, EntityDirtyMask.Spawned);
        return entity;
    }

    /// <summary>
    /// Spawns a physical circular entity and binds it to a unique authoritative <paramref name="networkId"/>.
    /// </summary>
    /// <param name="networkId">Non-zero unique network identifier.</param>
    /// <param name="position">Starting world position.</param>
    /// <param name="radius">Collision radius.</param>
    /// <returns>A new <see cref="Entity"/> handle.</returns>
    public Entity SpawnNetworkEntity(ulong networkId, Vector2 position, float radius = 0.5f)
    {
        if (networkId == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(networkId), "Network ID must be non-zero.");
        }

        if (_networkIdToEntity.ContainsKey(networkId))
        {
            throw new InvalidOperationException($"Network ID {networkId} is already bound to an active entity.");
        }

        Entity entity = this.SpawnEntity(position, radius);
        this.BindNetworkIdentity(entity, networkId);
        return entity;
    }

    /// <summary>
    /// Associates an existing alive entity with an authoritative <paramref name="networkId"/> for O(1) lookup.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="networkId">Non-zero network identifier.</param>
    public void BindNetworkIdentity(Entity entity, ulong networkId)
    {
        if (!_entities.IsAlive(entity))
        {
            throw new InvalidOperationException($"Entity {entity} is invalid or has been destroyed.");
        }

        if (networkId == 0)
        {
            throw new ArgumentOutOfRangeException(nameof(networkId), "Network ID must be non-zero.");
        }

        if (_networkIdToEntity.TryGetValue(networkId, out Entity existingOwner) && existingOwner != entity)
        {
            throw new InvalidOperationException($"Network ID {networkId} is already bound to {existingOwner}.");
        }

        if (_entities.TryGetComponent(entity, out NetworkIdentity previousIdentity) && previousIdentity.NetworkId != networkId)
        {
            _ = _networkIdToEntity.Remove(previousIdentity.NetworkId);
        }

        _entities.SetComponent(entity, new NetworkIdentity(networkId));
        _networkIdToEntity[networkId] = entity;
    }

    /// <summary>
    /// Resolves an alive <see cref="Entity"/> handle from its authoritative <paramref name="networkId"/> in O(1) time.
    /// </summary>
    /// <param name="networkId">Authoritative network identifier.</param>
    /// <param name="entity">The resolved entity handle when found.</param>
    /// <returns><see langword="true"/> if found and alive; otherwise, <see langword="false"/>.</returns>
    public bool TryGetEntityByNetworkId(ulong networkId, out Entity entity)
    {
        if (_networkIdToEntity.TryGetValue(networkId, out entity) && _entities.IsAlive(entity))
        {
            return true;
        }

        entity = Entity.Null;
        return false;
    }

    /// <summary>
    /// Attempts to read the <see cref="NetworkIdentity"/> attached to an entity.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="identity">The attached network identity if present.</param>
    /// <returns><see langword="true"/> if present; otherwise, <see langword="false"/>.</returns>
    public bool TryGetNetworkIdentity(Entity entity, out NetworkIdentity identity) =>
        _entities.TryGetComponent(entity, out identity);

    /// <summary>
    /// Sets the linear velocity of an entity that has one, marking it for replication only when the value changes.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="linear">New velocity.</param>
    public void SetLinearVelocity(Entity entity, Vector2 linear)
    {
        if (!this.Entities.HasVelocity(entity))
        {
            return;
        }

        ref Velocity2D velocity = ref this.Entities.GetVelocity(entity);
        if (velocity.Linear != linear)
        {
            velocity.Linear = linear;
            this.MarkDirty(entity, EntityDirtyMask.Velocity);
        }
    }

    /// <summary>
    /// Marks one or more replication dirty flags on an alive entity.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <param name="flags">Dirty flags to set.</param>
    public void MarkDirty(Entity entity, EntityDirtyMask flags)
    {
        if (!_entities.IsAlive(entity))
        {
            return;
        }

        ComponentPool<EntityDirtyMask> pool = _entities.GetPool<EntityDirtyMask>();
        if (pool.TryGet(entity.Id, out EntityDirtyMask current))
        {
            pool.Set(entity.Id, current | flags);
        }
        else
        {
            pool.Set(entity.Id, flags);
        }
    }

    /// <summary>
    /// Reads the pending replication dirty flags for an entity.
    /// </summary>
    /// <param name="entity">Target entity handle.</param>
    /// <returns>Current dirty flags, or <see cref="EntityDirtyMask.None"/>.</returns>
    public EntityDirtyMask GetDirtyFlags(Entity entity) =>
        _entities.TryGetComponent(entity, out EntityDirtyMask flags) ? flags : EntityDirtyMask.None;

    /// <summary>
    /// Clears pending replication dirty flags for all currently dirty entities in O(dirty) time.
    /// </summary>
    public void ClearAllDirtyFlags() => _entities.GetPool<EntityDirtyMask>().Clear();

    /// <summary>
    /// Despawns and cleans up an entity from the simulation world, unbinding any network identity and publishing
    /// <see cref="EntityDespawnedEvent"/>.
    /// </summary>
    /// <param name="entity">The entity to despawn.</param>
    public void DespawnEntity(Entity entity)
    {
        if (!_entities.IsAlive(entity))
        {
            return;
        }

        ulong networkId = _entities.TryGetComponent(entity, out NetworkIdentity identity) ? identity.NetworkId : 0UL;
        if (networkId != 0)
        {
            _ = _networkIdToEntity.Remove(networkId);
        }

        _ = _spatialGrid.Remove(entity.Id);
        _ = _entities.DestroyEntity(entity);
        this.Events.Publish(new EntityDespawnedEvent(entity, networkId));
    }

    private void RunSystems(SimulationPhase phase, FixedTickArgs args)
    {
        for (int i = 0; i < _systems.Count; i++)
        {
            if (_systems[i].Phase == phase)
            {
                _systems[i].Update(this, args);
            }
        }
    }
}
