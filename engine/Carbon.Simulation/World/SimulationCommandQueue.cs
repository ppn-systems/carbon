// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.ECS.Systems;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;

namespace Carbon.Simulation.World;

/// <summary>
/// Thread-safe incoming command buffer and deterministic tick-start command applier for <see cref="WorldSimulation"/>.
/// </summary>
internal sealed class SimulationCommandQueue
{
    private const int MaxCommandsPerTick = 16384;

    private readonly ConcurrentQueue<SimulationCommand> _commandQueue = new();
    private readonly EntityRegistry _entities;
    private readonly SpatialHashGrid2D _spatialGrid;
    private readonly Action<Entity, EntityDirtyMask> _markDirty;

    public SimulationCommandQueue(
        EntityRegistry entities,
        SpatialHashGrid2D spatialGrid,
        Action<Entity, EntityDirtyMask> markDirty)
    {
        _entities = entities;
        _spatialGrid = spatialGrid;
        _markDirty = markDirty;
    }

    public int PendingCount => _commandQueue.Count;

    public void Enqueue(in SimulationCommand command) => _commandQueue.Enqueue(command);

    public void Drain(IWorldPhysics2D? physics)
    {
        int processed = 0;
        while (processed < MaxCommandsPerTick && _commandQueue.TryDequeue(out SimulationCommand cmd))
        {
            processed++;
            switch (cmd.Kind)
            {
                case SimulationCommandKind.SetMoveInput:
                    this.ApplyMoveInput(in cmd, physics);
                    break;

                case SimulationCommandKind.Teleport:
                    this.ApplyTeleport(in cmd);
                    break;

                case SimulationCommandKind.None:
                default:
                    break;
            }
        }
    }

    private void ApplyMoveInput(in SimulationCommand cmd, IWorldPhysics2D? physics)
    {
        if (!_entities.IsAlive(cmd.Entity) || !_entities.HasVelocity(cmd.Entity))
        {
            return;
        }

        bool isNoClip = _entities.HasCollider(cmd.Entity) && _entities.GetCollider(cmd.Entity).Mask == 0U;
        if (cmd.Jump && !isNoClip)
        {
            _ = JumpSystem.TryStartJump(_entities, cmd.Entity);
        }

        ref Velocity2D vel = ref _entities.GetVelocity(cmd.Entity);
        bool hasTransform = _entities.HasTransform(cmd.Entity);
        Vector2 position = hasTransform ? _entities.GetTransform(cmd.Entity).Position : default;
        IWorldPhysics2D? movePhysics = hasTransform && !isNoClip ? physics : null;
        Vector2 linear = vel.Linear;
        if (MovementSystem.ApplyMoveInput(cmd.Vector, cmd.BaseSpeed, position, vel.Drag, movePhysics, ref linear, cmd.HullSpeed))
        {
            vel.Linear = linear;
            vel.Afloat = MovementSystem.IsAfloat(cmd.HullSpeed, position, movePhysics);
            _markDirty(cmd.Entity, EntityDirtyMask.Velocity);
        }
    }

    private void ApplyTeleport(in SimulationCommand cmd)
    {
        if (!_entities.IsAlive(cmd.Entity) || !_entities.HasTransform(cmd.Entity))
        {
            return;
        }

        ref Transform2D transform = ref _entities.GetTransform(cmd.Entity);
        transform.Position = cmd.Vector;
        _entities.SetPreviousTransform(cmd.Entity, new PreviousTransform2D(cmd.Vector, transform.Rotation));
        if (_entities.HasCollider(cmd.Entity))
        {
            Aabb2D bounds = Collider2DMath.GetWorldAabb(in _entities.GetCollider(cmd.Entity), cmd.Vector);
            _ = _spatialGrid.Update(cmd.Entity.Id, in bounds);
        }

        _markDirty(cmd.Entity, EntityDirtyMask.Transform);
    }
}
