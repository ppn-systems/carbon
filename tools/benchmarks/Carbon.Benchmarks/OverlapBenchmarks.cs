// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Benchmarks;

/// <summary>
/// The circle overlap query over entities: a reach of the size a swing or a target search has, the same with a result
/// buffer too small for what is found, and one so wide that its candidates overflow the stack scratch.
/// </summary>
[MemoryDiagnoser]
public class OverlapBenchmarks
{
    private const int EntityCount = 3_000;
    private const float Side = 2_000f;
    private const int Centers = 256;

    private readonly Entity[] _results = new Entity[EntityCount];
    private readonly Entity[] _fewResults = new Entity[8];
    private readonly Vector2[] _centers = new Vector2[Centers];
    private WorldSimulation _world = null!;
    private int _next;

    /// <summary>Spreads the entities evenly over a square.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _world = new WorldSimulation(tickRate: 30, cellSize: 32f);
        Random random = new(1234);
        for (int i = 0; i < EntityCount; i++)
        {
            _ = _world.SpawnEntity(new Vector2(random.NextSingle() * Side, random.NextSingle() * Side), radius: 8f);
        }

        for (int i = 0; i < Centers; i++)
        {
            _centers[i] = new Vector2(random.NextSingle() * Side, random.NextSingle() * Side);
        }
    }

    /// <summary>A reach of 64 units with room for everything found.</summary>
    [Benchmark]
    public int Reach() => this.Query(64f, _results);

    /// <summary>A reach of 200 units that keeps only the nearest eight.</summary>
    [Benchmark]
    public int NearestEight() => this.Query(200f, _fewResults);

    /// <summary>A reach of 700 units, whose candidates overflow the stack scratch.</summary>
    [Benchmark]
    public int Wide() => this.Query(700f, _results);

    private int Query(float radius, Entity[] results)
    {
        _next = (_next + 1) % Centers;
        _world.Overlaps.Circle(_centers[_next], radius, results, out int count);
        return count;
    }
}
