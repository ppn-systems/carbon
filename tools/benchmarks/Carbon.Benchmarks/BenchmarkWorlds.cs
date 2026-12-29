// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Benchmarks;

/// <summary>Worlds of seed 1337 with one chunk picked for the ground it has, for the client's bake benchmarks.</summary>
internal static class BenchmarkWorlds
{
    private const ulong Seed = 1337UL;
    private const int SearchRadius = 24;

    /// <summary>Flat dry land: no water and no height in or beside the chunk.</summary>
    public static (ChunkWorld2D World, Chunk2D Chunk) OpenLand() =>
        Picked(static (water, _, raised) => water == 0 && raised == 0 ? 1 : 0);

    /// <summary>The chunk that has the most of water, dry land and raised ground together.</summary>
    public static (ChunkWorld2D World, Chunk2D Chunk) ShoreWithCliffs() =>
        Picked(static (water, land, raised) => Math.Min(Math.Min(water, land), raised));

    /// <summary>Open land with nine closed houses of five tiles by five: walls, floors, a door, a bed and a stove.</summary>
    public static (ChunkWorld2D World, Chunk2D Chunk) Village()
    {
        (ChunkWorld2D world, Chunk2D chunk) = OpenLand();
        int left = (chunk.ChunkX * Chunk2D.Size) + 4;
        int top = (chunk.ChunkY * Chunk2D.Size) + 4;
        for (int house = 0; house < 9; house++)
        {
            House(world, left + (house % 3 * 8), top + (house / 3 * 8));
        }

        return (world, chunk);
    }

    private static void House(ChunkWorld2D world, int left, int top)
    {
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                bool edge = x is 0 or 4 || y is 0 or 4;
                StructureKind kind = !edge ? StructureKind.WoodFloor
                    : x == 2 && y == 4 ? StructureKind.WoodDoor
                    : StructureKind.WoodWall;
                world.Buildings.ForcePlaceStructure(left + x, top + y, kind);
            }
        }

        world.Buildings.ForcePlaceStructure(left + 1, top + 1, StructureKind.WoodBed);
        world.Buildings.ForcePlaceStructure(left + 3, top + 1, StructureKind.Stove);
    }

    private static (ChunkWorld2D World, Chunk2D Chunk) Picked(Func<int, int, int, int> score)
    {
        ProceduralWorldGenerator generator = new(Seed);
        (int spawnX, int spawnY) = generator.SpawnTile;
        int bestScore = 0;
        (int X, int Y) best = default;
        for (int dy = -SearchRadius; dy <= SearchRadius; dy++)
        {
            for (int dx = -SearchRadius; dx <= SearchRadius; dx++)
            {
                int chunkX = (spawnX / Chunk2D.Size) + dx;
                int chunkY = (spawnY / Chunk2D.Size) + dy;
                int water = 0;
                int land = 0;
                int raised = 0;
                for (int y = 0; y < Chunk2D.Size; y += 2)
                {
                    for (int x = 0; x < Chunk2D.Size; x += 2)
                    {
                        MapTile tile = generator.SampleTile((chunkX * Chunk2D.Size) + x, (chunkY * Chunk2D.Size) + y);
                        water += WaterWading.IsWater(tile.Biome) ? 1 : 0;
                        land += WaterWading.IsWater(tile.Biome) ? 0 : 1;
                        raised += tile.HeightLevel > 0 ? 1 : 0;
                    }
                }

                int found = score(water, land, raised);
                if (found > bestScore)
                {
                    (bestScore, best) = (found, (chunkX, chunkY));
                }
            }
        }

        if (bestScore == 0)
        {
            throw new InvalidOperationException("No chunk of the kind near the spawn.");
        }

        ChunkWorld2D world = new(generator);
        float span = Chunk2D.Size * world.TileSize;
        world.UpdateAroundPosition(new Vector2((best.X + 0.5f) * span, (best.Y + 0.5f) * span), chunkRadius: 3, evictionRadius: 8);
        return world.Chunks.TryGet(best.X, best.Y, out Chunk2D? chunk)
            ? (world, chunk!)
            : throw new InvalidOperationException("The picked chunk did not load.");
    }
}
