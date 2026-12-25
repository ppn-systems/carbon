// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Benchmarks;

/// <summary>Spawning and despawning in a populated world, with the components a moving body carries.</summary>
[MemoryDiagnoser]
public class EntityLifeBenchmarks
{
    private const int Residents = 2_000;
    private const int Batch = 100;

    private readonly Entity[] _spawned = new Entity[Batch];
    private WorldSimulation _world = null!;

    /// <summary>Fills the world with residents, so that pools and grid cells are not empty.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _world = new WorldSimulation(tickRate: 30, cellSize: 32f);
        for (int i = 0; i < Residents; i++)
        {
            _ = this.Spawn(i);
        }

        _world.ClearAllDirtyFlags();
    }

    /// <summary>Spawns a hundred bodies and despawns them again.</summary>
    [Benchmark]
    public void SpawnAndDespawn()
    {
        for (int i = 0; i < Batch; i++)
        {
            _spawned[i] = this.Spawn(i);
        }

        for (int i = 0; i < Batch; i++)
        {
            _world.DespawnEntity(_spawned[i]);
        }

        _world.Events.ClearAll();
        _world.ClearAllDirtyFlags();
    }

    private Entity Spawn(int i)
    {
        Entity entity = _world.SpawnEntity(new Vector2(i % 50 * 40f, i / 50 * 40f), radius: 8f);
        _world.Entities.SetVelocity(entity, new Velocity2D(0f, 0f, 5f));
        _world.Entities.SetHealth(entity, new HealthComponent(100f, 100f));
        return entity;
    }
}
