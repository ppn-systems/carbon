// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using BenchmarkDotNet.Attributes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;

namespace Carbon.Benchmarks;

/// <summary>One tile path on a streamed procedural <see cref="ChunkWorld2D"/>, as a monster's chase asks for it.</summary>
[MemoryDiagnoser]
public class PathfindingBenchmarks
{
    private readonly GridPathfinder _pathfinder = new();
    private readonly (int X, int Y)[] _path = new (int X, int Y)[512];
    private TileWalkabilityGrid _open = null!;
    private TileWalkabilityGrid _village = null!;
    private Route _inTheOpen;
    private Route _throughVillage;
    private Route _unreachable;

    /// <summary>Loads the chunks around the spawn, builds a village in one world and picks a route for each case.</summary>
    [GlobalSetup]
    public void Setup()
    {
        ChunkWorld2D open = Loaded();
        _open = new TileWalkabilityGrid(open);
        _inTheOpen = this.PickOpen(open);

        // Twenty-five closed houses of five tiles by five, a lane of two tiles between them, built around the spawn.
        ChunkWorld2D village = Loaded();
        (int spawnX, int spawnY) = village.SpawnTile;
        for (int house = 0; house < 25; house++)
        {
            int left = spawnX - 17 + (house % 5 * 7);
            int top = spawnY - 17 + (house / 5 * 7);
            for (int i = 0; i < 5; i++)
            {
                village.Buildings.ForcePlaceStructure(left + i, top, StructureKind.WoodWall);
                village.Buildings.ForcePlaceStructure(left, top + i, StructureKind.WoodWall);
                village.Buildings.ForcePlaceStructure(left + 4, top + i, StructureKind.WoodWall);
                village.Buildings.ForcePlaceStructure(left + i, top + 4, StructureKind.WoodWall);
            }
        }

        _village = new TileWalkabilityGrid(village);

        // From a lane in the north-west to a lane past the middle, and into a closed house.
        (int X, int Y) from = (spawnX - 12, spawnY - 12);
        _throughVillage = this.Require(_village, from, (spawnX + 2, spawnY + 2), found: true);
        _unreachable = this.Require(_village, from, (spawnX - 1, spawnY - 1), found: false);
    }

    /// <summary>A path over open ground.</summary>
    [Benchmark]
    public PathSearchStatus InTheOpen() => this.Find(_open, _inTheOpen);

    /// <summary>A path along the lanes of a village.</summary>
    [Benchmark]
    public PathSearchStatus ThroughVillage() => this.Find(_village, _throughVillage);

    /// <summary>A search for a goal behind closed walls.</summary>
    [Benchmark]
    public PathSearchStatus ToUnreachableGoal() => this.Find(_village, _unreachable);

    private static ChunkWorld2D Loaded()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(12345UL));
        world.UpdateAroundPosition(world.SpawnWorldPosition, chunkRadius: 2, evictionRadius: 8);
        return world;
    }

    // Twenty tiles east and south of a walkable tile near the spawn: the first pair a path joins.
    private Route PickOpen(ChunkWorld2D world)
    {
        (int spawnX, int spawnY) = world.SpawnTile;
        for (int offset = 0; offset < 32; offset++)
        {
            Route route = new((spawnX + offset, spawnY), (spawnX + offset + 20, spawnY + 20));
            if (this.Find(_open, route) == PathSearchStatus.Found)
            {
                return route;
            }
        }

        throw new InvalidOperationException("No open route near the spawn.");
    }

    private Route Require(TileWalkabilityGrid grid, (int X, int Y) start, (int X, int Y) goal, bool found)
    {
        Route route = new(start, goal);
        PathSearchStatus status = this.Find(grid, route);
        return (found ? status == PathSearchStatus.Found : status is PathSearchStatus.Unreachable or PathSearchStatus.SearchLimitReached)
            ? route
            : throw new InvalidOperationException($"The route {start} to {goal} answered {status}.");
    }

    private PathSearchStatus Find(TileWalkabilityGrid grid, Route route) =>
        _pathfinder.FindPath(grid, route.Start, route.Goal, _path, out _);

    private readonly record struct Route((int X, int Y) Start, (int X, int Y) Goal);
}
