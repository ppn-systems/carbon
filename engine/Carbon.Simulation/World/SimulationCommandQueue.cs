// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Concurrent;
using System.Numerics;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Movement;
using Carbon.Simulation.Networking;

namespace Carbon.Simulation.World;

/// <summary>
/// Thread-safe incoming command buffer and deterministic tick-start command applier for <see cref="WorldSimulation"/>.
/// </summary>
internal sealed class SimulationCommandQueue
{
    private const int MaxCommandsPerTick = 16384;

    private readonly ConcurrentQueue<SimulationCommand> _commandQueue = new();
    private readonly WorldSimulation _world;

    public SimulationCommandQueue(WorldSimulation world) => _world = world;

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
        EntityRegistry entities = _world.Entities;
        if (!entities.IsAlive(cmd.Entity) || !entities.HasVelocity(cmd.Entity))
        {
            return;
        }

        ref Velocity2D velocity = ref entities.GetVelocity(cmd.Entity);
        MoverState mover = new() { HasCollider = entities.HasCollider(cmd.Entity), Velocity = velocity.Linear, Afloat = velocity.Afloat };
        if (mover.HasCollider)
        {
            mover.Collider = entities.GetCollider(cmd.Entity);
        }

        if (cmd.Jump && entities.TryGetComponent(cmd.Entity, out JumpComponent jump))
        {
            mover.Jump = jump;
        }

        // A mover without a transform stands nowhere, and so on no terrain.
        bool hasTransform = entities.HasTransform(cmd.Entity);
        Vector2 position = hasTransform ? entities.GetTransform(cmd.Entity).Position : default;
        MoveIntent intent = new(cmd.Vector, cmd.BaseSpeed, cmd.Jump, cmd.HullSpeed);
        MoveInputEffect effect = MoveInputRule.Apply(in intent, position, velocity.Drag, hasTransform ? physics : null, ref mover);
        if (effect.Jumped)
        {
            entities.SetComponent(cmd.Entity, in mover.Jump);
            if (mover.HasCollider)
            {
                entities.GetCollider(cmd.Entity) = mover.Collider;
            }
        }

        if (effect.Steered)
        {
            velocity.Linear = mover.Velocity;
            velocity.Afloat = mover.Afloat;
            _world.MarkDirty(cmd.Entity, EntityDirtyMask.Velocity);
        }
    }

    private void ApplyTeleport(in SimulationCommand cmd)
    {
        if (!_world.Entities.IsAlive(cmd.Entity) || !_world.Entities.HasTransform(cmd.Entity))
        {
            return;
        }

        _world.Place(cmd.Entity, cmd.Vector);
        _world.MarkDirty(cmd.Entity, EntityDirtyMask.Transform);
    }
}
