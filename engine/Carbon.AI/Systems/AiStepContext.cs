// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Physics.Obstacles;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Systems;

/// <summary>
/// Everything one <see cref="AiStateMachine"/> step reads for one entity on one tick: the world, the
/// entity, its position and size, its terrain and tactics, the night-scaled aggro and leash, the tick, the scratch
/// buffers and the shared path budget. Built once per entity in <see cref="AiStateMachine.StepEntity"/>; never stored.
/// The brain is passed separately, as the state the step changes, and so are the attachment stores (ADR-044: a
/// reusable attachment store is never kept in a field).
/// </summary>
internal ref struct AiStepContext
{
    public WorldSimulation World;
    public EntityRegistry Entities;
    public IWorldPhysics2D? Physics;
    public Entity Entity;
    public Vector2 Position;
    public float EntityRadius;
    public ref readonly AiActorTerrain Terrain;
    public ref readonly AiTacticsComponent Tactics;
    public float AggroMultiplier;
    public float DetectionScale;
    public float LeashRadiusSquared;
    public float StatusSpeedScale;
    public ulong TickIndex;
    public float DeltaTime;
    public uint ElapsedTicks;
    public Span<Entity> AggroScratch;
    public Span<Entity> NeighborScratch;
    public ref AiPathBudget Budget;
    public Action<WorldSimulation, Entity>? OnFleeStarted;
    public bool IsWindingUp;
}
