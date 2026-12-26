// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using BenchmarkDotNet.Attributes;
using Carbon.Maps.Building.Structures;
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
    private readonly Vector2[] _besideWalls = new Vector2[Samples];
    private readonly Vector2[] _inVillage = new Vector2[Samples];
    private ChunkWorld2D _world = null!;
    private ChunkWorld2D _village = null!;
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

        this.BuildVillage(random);
    }

    /// <summary>Pushes one circle out of terrain and props.</summary>
    [Benchmark]
    public bool ResolveCircle()
    {
        Vector2 position = _points[this.Next()];
        return _world.Physics.ResolveCircleCollision(ref position, Radius, uint.MaxValue, out _);
    }

    /// <summary>Casts one 200-unit ray, as monster steering does.</summary>
    [Benchmark]
    public bool Raycast()
    {
        int i = this.Next();
        Ray2D ray = new(_points[i], _directions[i], 200f);
        return _world.Physics.RaycastWay(in ray, uint.MaxValue, out _);
    }

    /// <summary>Reads one tile of a loaded chunk.</summary>
    [Benchmark]
    public bool PeekTile()
    {
        Vector2 point = _points[this.Next()];
        return _world.Ground.PeekTile((int)MathF.Floor(point.X / 32f), (int)MathF.Floor(point.Y / 32f)).IsSolid;
    }

    /// <summary>Pushes one circle that overlaps a wall of the village.</summary>
    [Benchmark]
    public bool ResolveCircleBesideWall()
    {
        Vector2 position = _besideWalls[this.Next()];
        return _village.Physics.ResolveCircleCollision(ref position, Radius, uint.MaxValue, out _);
    }

    /// <summary>Casts one 400-unit ray across the houses of a village.</summary>
    [Benchmark]
    public bool RaycastThroughVillage()
    {
        int i = this.Next();
        Ray2D ray = new(_inVillage[i], _directions[i], 400f);
        return _village.Physics.RaycastWay(in ray, uint.MaxValue, out _);
    }

    /// <summary>Asks for a line of sight over the same ray, as a shot and a blow do.</summary>
    [Benchmark]
    public bool SightThroughVillage()
    {
        int i = this.Next();
        Ray2D ray = new(_inVillage[i], _directions[i], 400f);
        return _village.Physics.RaycastSight(in ray, out _);
    }

    // Twenty-five closed houses of five tiles by five, a lane of two tiles between them, built around the spawn.
    private void BuildVillage(Random random)
    {
        _village = new ChunkWorld2D(new ProceduralWorldGenerator(12345UL));
        (int spawnX, int spawnY) = _village.SpawnTile;
        _village.UpdateAroundPosition(_village.SpawnWorldPosition, chunkRadius: 2, evictionRadius: 8);
        List<(int X, int Y)> walls = [];
        for (int house = 0; house < 25; house++)
        {
            int left = spawnX - 17 + (house % 5 * 7);
            int top = spawnY - 17 + (house / 5 * 7);
            for (int i = 0; i < 5; i++)
            {
                walls.Add((left + i, top));
                walls.Add((left, top + i));
                walls.Add((left + 4, top + i));
                walls.Add((left + i, top + 4));
            }
        }

        foreach ((int x, int y) in walls)
        {
            _village.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodWall);
        }

        for (int i = 0; i < Samples; i++)
        {
            (int x, int y) = walls[random.Next(walls.Count)];
            _besideWalls[i] = new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f) +
                new Vector2((random.NextSingle() - 0.5f) * 44f, (random.NextSingle() - 0.5f) * 44f);
        }

        this.PickRayOrigins(random, spawnX, spawnY);
    }

    // Each ray starts on a tile nothing fills, in a lane or in a house, so it crosses the village before it ends.
    private void PickRayOrigins(Random random, int spawnX, int spawnY)
    {
        for (int i = 0; i < Samples;)
        {
            int x = spawnX - 17 + random.Next(33);
            int y = spawnY - 17 + random.Next(33);
            if (_village.Buildings.IsSolidAt(x, y) || _village.Props.HasSolidPropAt(x, y) || _village.Ground.PeekTile(x, y).IsSolid)
            {
                continue;
            }

            _inVillage[i++] = new Vector2((x + 0.5f) * 32f, (y + 0.5f) * 32f);
        }
    }

    private int Next() => _next = (_next + 1) % Samples;
}
