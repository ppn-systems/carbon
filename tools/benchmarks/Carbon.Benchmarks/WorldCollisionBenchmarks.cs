// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Physics.Shapes;

namespace Carbon.Benchmarks;

/// <summary>Terrain and prop queries on a streamed procedural <see cref="ChunkWorld2D"/> around its spawn.</summary>
[MemoryDiagnoser]
public class WorldCollisionBenchmarks
{
    private const int Samples = 256;
    private const float Radius = 7f;

    private readonly Vector2[] _points = new Vector2[Samples];
    private readonly Vector2[] _directions = new Vector2[Samples];
    private ChunkWorld2D _world = null!;
    private int _next;

    /// <summary>Loads the chunks around the spawn and picks fixed sample points in them.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _world = new ChunkWorld2D(new ProceduralWorldGenerator(12345UL));
        Vector2 spawn = _world.SpawnWorldPosition;
        _world.UpdateAroundPosition(spawn, chunkRadius: 2, evictionRadius: 8);
        Random random = new(1234);
        for (int i = 0; i < Samples; i++)
        {
            _points[i] = spawn + new Vector2((random.NextSingle() - 0.5f) * 1600f, (random.NextSingle() - 0.5f) * 1600f);
            float angle = random.NextSingle() * MathF.Tau;
            _directions[i] = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        }
    }

    /// <summary>Pushes one circle out of terrain and props.</summary>
    [Benchmark]
    public bool ResolveCircle()
    {
        Vector2 position = _points[this.Next()];
        return _world.ResolveCircleCollision(ref position, Radius, out _);
    }

    /// <summary>Casts one 200-unit ray, as monster steering does.</summary>
    [Benchmark]
    public bool Raycast()
    {
        int i = this.Next();
        Ray2D ray = new(_points[i], _directions[i], 200f);
        return _world.Raycast(in ray, out _);
    }

    /// <summary>Reads one tile of a loaded chunk.</summary>
    [Benchmark]
    public bool PeekTile()
    {
        Vector2 point = _points[this.Next()];
        return _world.PeekTileAtWorld((int)MathF.Floor(point.X / 32f), (int)MathF.Floor(point.Y / 32f)).IsSolid;
    }

    private int Next() => _next = (_next + 1) % Samples;
}
