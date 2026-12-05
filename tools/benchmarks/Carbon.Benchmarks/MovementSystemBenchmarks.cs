// Copyright (c) 2026 PPN Systems. All rights reserved.

using BenchmarkDotNet.Attributes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.Benchmarks;

/// <summary>One fixed-tick <see cref="Carbon.Simulation.ECS.Systems.MovementSystem"/> step over many moving entities.</summary>
[MemoryDiagnoser]
public class MovementSystemBenchmarks
{
    private const float TickSeconds = 1f / 20f;

    private EntityRegistry _entities = null!;

    /// <summary>Number of moving entities.</summary>
    [Params(1_000, 10_000)]
    public int EntityCount { get; set; }

    /// <summary>Creates the entities with a transform and a velocity.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _entities = new EntityRegistry(this.EntityCount);
        for (int i = 0; i < this.EntityCount; i++)
        {
            Entity entity = _entities.CreateEntity();
            _entities.SetTransform(entity, new Transform2D(i % 100 * 16f, i / 100 * 16f));
            _entities.SetVelocity(entity, new Velocity2D(30f, -15f, drag: 0.5f));
        }
    }

    /// <summary>Integrates every entity once without world collision.</summary>
    [Benchmark]
    public void Update() => Carbon.Simulation.ECS.Systems.MovementSystem.Update(_entities, TickSeconds);
}
