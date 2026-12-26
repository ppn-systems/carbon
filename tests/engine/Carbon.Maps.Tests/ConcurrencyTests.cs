// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class ConcurrencyTests
{
    [Fact]
    public void GenerateChunk_FromManyThreads_MatchesSequentialOutput()
    {
        const int N = 48;
        ulong[] sequential = new ulong[N];
        ProceduralWorldGenerator seqGen = new(9UL);
        for (int i = 0; i < N; i++)
        {
            sequential[i] = Hash(seqGen.GenerateChunk(i % 8 * 9, i / 8 * 9));
        }

        // A fresh generator shared by all threads: river regions, landmark sites and layouts are built
        // concurrently and must come out exactly as when built one at a time.
        ProceduralWorldGenerator shared = new(9UL);
        ulong[] parallel = new ulong[N];
        _ = Parallel.For(0, N, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            parallel[i] = Hash(shared.GenerateChunk(i % 8 * 9, i / 8 * 9)));

        Assert.Equal(sequential, parallel);
    }

    [Fact]
    public void ChunkWorld_ConcurrentReadsAndEdits_StayConsistent()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(5UL));
        (int sx, int sy) = world.SpawnTile;
        List<(int X, int Y)> props = DestructibleProps(world, count: 8);

        _ = Parallel.For(0, 64, i =>
        {
            if (i % 8 == 0)
            {
                (int x, int y) = props[i / 8];
                _ = world.PropEdits.Strikes.TryDamagePropAt(x, y, 1_000_000f, byte.MaxValue, respawnAtTick: 0UL, out _);
            }

            _ = world.Chunks.LoadTile(sx + i, sy + (i % 5));
            _ = world.Ground.PeekTile(sx - i, sy - i);
            world.UpdateAroundPosition(world.SpawnWorldPosition, 2, 4);
        });

        foreach ((int x, int y) in props)
        {
            Assert.True(world.Props.TryGetPropAt(x, y, out MapProp after));
            Assert.True(after.Destructibility.IsDestroyed);
        }
    }

    // Standing props near the spawn, one tile each.
    private static List<(int X, int Y)> DestructibleProps(ChunkWorld2D world, int count)
    {
        (int sx, int sy) = world.SpawnTile;
        Chunk2D chunk = world.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(sx), Chunk2D.ToChunkCoord(sy));
        List<(int X, int Y)> found =
        [
            .. chunk.Props
                .Where(prop => prop.Destructibility.IsDestructible && !prop.Destructibility.IsDestroyed)
                .Take(count)
                .Select(prop => ((chunk.ChunkX * Chunk2D.Size) + prop.LocalTileX, (chunk.ChunkY * Chunk2D.Size) + prop.LocalTileY)),
        ];
        Assert.Equal(count, found.Count);
        return found;
    }

    private static ulong Hash(Chunk2D chunk)
    {
        ulong h = 1469598103934665603UL;
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                h = (h ^ (ulong)chunk.GetTile(x, y).GetHashCode()) * 1099511628211UL;
            }
        }

        for (int i = 0; i < chunk.Props.Count; i++)
        {
            h = (h ^ (ulong)chunk.Props[i].GetHashCode()) * 1099511628211UL;
        }

        return (h ^ (ulong)chunk.PointsOfInterest.Count) * 1099511628211UL;
    }
}
