// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-214: the chunks a stream is about to need are made on the background workers. The world stays the same, recorded
/// changes are in what is published, nothing is waited for and nothing is left behind. Runs in the generation group, so
/// the thread-pool timing of other tests cannot stretch the background work past the waits.
/// </summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class ChunksAheadTests
{
    private const ulong Seed = 1337UL;
    private const float TileSize = 32f;
    private const float ChunkSpan = Chunk2D.Size * TileSize;
    private const int Radius = 2;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(120);

    [Fact]
    public void UpdateAroundPosition_WithAndWithoutWorkAhead_PublishesTheSameChunks()
    {
        ProceduralWorldGenerator ahead = new(Seed);
        ChunkWorld2D with = new(ahead, TileSize);
        ChunkWorld2D without = new(new ProceduralWorldGenerator(Seed), TileSize);
        int taken = 0;

        for (int step = 0; step <= 12; step++)
        {
            // The column the next step loads was made ahead by the one before.
            if (step > 0)
            {
                with.Chunks.TryGet(step + Radius, 0, out _).Should().BeFalse();
                taken += with.Chunks.Ahead!.ReadyCount;
            }

            Walk(with, ahead, step);
            without.UpdateAroundPosition(At(step, 0), Radius, evictionRadius: 8);
        }

        taken.Should().BeGreaterThan(0);
        with.Chunks.ActiveCount.Should().Be(without.Chunks.ActiveCount);
        foreach (Chunk2D expected in without.Chunks.Active)
        {
            with.Chunks.TryGet(expected.ChunkX, expected.ChunkY, out Chunk2D? actual).Should().BeTrue();
            ShouldHoldTheSame(actual!, expected);
        }
    }

    [Fact]
    public void UpdateAroundPosition_ChangeRecordedAfterTheChunkWasMadeAhead_IsInThePublishedChunk()
    {
        const int NextX = Radius + 1;
        ChunkWorld2D donor = new(new ProceduralWorldGenerator(Seed), TileSize);
        Chunk2D made = donor.Chunks.GetOrCreate(NextX, 0);
        MapProp target = made.Props.First(p => p.Destructibility.IsDestructible && !p.Destructibility.IsDestroyed);
        int wx = (NextX * Chunk2D.Size) + target.LocalTileX;
        int wy = (0 * Chunk2D.Size) + target.LocalTileY;
        donor.PropEdits.Strikes.TryDamagePropAt(wx, wy, 1f, byte.MaxValue, respawnAtTick: 0UL, out _).Should().BeTrue();
        donor.TryGetDelta(NextX, 0, out ChunkDelta? delta).Should().BeTrue();

        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        Walk(world, generator, 0);
        world.Chunks.TryGet(NextX, 0, out _).Should().BeFalse();
        world.Chunks.Ahead!.ReadyCount.Should().BeGreaterThan(0);
        world.ImportDelta(delta!).Should().BeTrue();

        Walk(world, generator, 1);

        world.Chunks.TryGet(NextX, 0, out _).Should().BeTrue();
        world.Props.TryGetPropAt(wx, wy, out MapProp after).Should().BeTrue();
        after.Destructibility.CurrentDurability.Should().Be(target.Destructibility.CurrentDurability - 1f);
    }

    [Fact]
    public void UpdateAroundPosition_ChunkStillBeingMade_IsMadeOnTheSpotAndItsBufferIsNotReused()
    {
        using ManualResetEventSlim release = new(false);
        HeldStage held = new(release, Environment.CurrentManagedThreadId);
        ProceduralWorldGenerator generator = new(Seed, extraChunkStages: [held]);
        ChunkWorld2D world = new(generator, TileSize);
        world.UpdateAroundPosition(At(0, 0), Radius, evictionRadius: 8, stream: 1UL);
        SpinWait.SpinUntil(() => held.Holding > 0, s_timeout).Should().BeTrue("a worker is in the middle of a chunk");
        Chunk2D writing = held.Chunk!;
        int x = writing.ChunkX;
        int y = writing.ChunkY;

        // Returns although the worker never finishes that chunk.
        Chunk2D published = world.Chunks.GetOrCreate(x, y);

        published.Should().NotBeSameAs(writing, "the worker still writes to its buffer");
        world.Chunks.PooledCount.Should().Be(0, "it goes back to the pool only once the worker has finished");
        release.Set();
        generator.Sites.WaitIdle(s_timeout).Should().BeTrue();
        ShouldHoldTheSame(published, new ProceduralWorldGenerator(Seed).GenerateChunk(x, y));
    }

    [Fact]
    public void ReleaseStream_WithChunksMadeAhead_LeavesNoJobAndNoKeptChunk()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        Walk(world, generator, 0);
        world.Chunks.Ahead!.ReadyCount.Should().BeGreaterThan(0);

        world.ReleaseStream(1UL);

        world.Chunks.Ahead.Count.Should().Be(0);
        generator.Sites.WaitIdle(s_timeout).Should().BeTrue();
    }

    [Fact]
    public void UpdateAroundPosition_AfterAJump_KeepsNothingOfTheLandLeft()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        Walk(world, generator, 0);
        int ring = world.Chunks.Ahead!.Count;

        Walk(world, generator, 200);

        world.Chunks.Ahead.Count.Should().Be(ring);
    }

    [Fact]
    public void StopBackgroundBuilds_WithChunksQueued_LeavesNoJobAndNoKeptChunk()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        for (ulong stream = 1; stream <= 6; stream++)
        {
            world.UpdateAroundPosition(At((int)stream * 40, 0), Radius, evictionRadius: 8, stream);
        }

        world.StopBackgroundBuilds(s_timeout).Should().BeTrue();

        world.Chunks.Ahead!.Count.Should().Be(0);
        generator.Sites.IsIdle.Should().BeTrue();
        world.Chunks.Ahead.Request(1UL, centerX: 900, centerY: 0, radius: Radius + 1);
        world.Chunks.Ahead.Count.Should().Be(0, "a stopped world makes nothing ahead");
        generator.Sites.IsIdle.Should().BeTrue();
    }

    [Fact]
    public void UpdateAroundPosition_MoreWantedThanTheBound_KeepsNoMoreThanTheBound()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);

        // Each stream wants the ring of 24 chunks around its own.
        for (ulong stream = 1; stream <= (ChunksAhead.Capacity / 24) + 8; stream++)
        {
            world.UpdateAroundPosition(At((int)stream * 40, 0), Radius, evictionRadius: 8, stream);
            world.Chunks.Ahead!.Count.Should().BeLessThanOrEqualTo(ChunksAhead.Capacity);
        }

        world.Chunks.Ahead!.Count.Should().Be(ChunksAhead.Capacity);
        world.StopBackgroundBuilds(s_timeout).Should().BeTrue();
    }

    // Land walked back and forth: the loaded chunks stay resident, and each crossing still asks for what is ahead. A chunk
    // that has to be loaded costs a node of the resident table whether it was made ahead or not (ALLOC-12 budgets it).
    [Fact]
    public void UpdateAroundPosition_WalkingOnInWarmedUpLand_AllocatesNothing()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        for (int i = 0; i < 16; i++)
        {
            Walk(world, generator, i % 4);
        }

        world.Chunks.Ahead!.ReadyCount.Should().BeGreaterThan(0);

        // The workers are idle before each crossing, so each one that has chunks to queue also starts them.
        long bytes = 0;
        for (int i = 0; i < 64; i++)
        {
            generator.Sites.WaitIdle(s_timeout).Should().BeTrue();
            Vector2 position = At(i % 4, 0);
            AllocationWindow window = AllocationProbe.Start();
            world.UpdateAroundPosition(position, Radius, evictionRadius: 8, stream: 1UL);
            bytes += window.Stop(1).Bytes;
        }

        bytes.Should().Be(0);
    }

    private static Vector2 At(int chunkX, int chunkY) => new((chunkX + 0.5f) * ChunkSpan, (chunkY + 0.5f) * ChunkSpan);

    private static void Walk(ChunkWorld2D world, ProceduralWorldGenerator generator, int step)
    {
        world.UpdateAroundPosition(At(step, 0), Radius, evictionRadius: 8, stream: 1UL);
        generator.Sites.WaitIdle(s_timeout).Should().BeTrue("the background work settles");
    }

    private static void ShouldHoldTheSame(Chunk2D actual, Chunk2D expected)
    {
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                actual.GetTile(x, y).Should().Be(expected.GetTile(x, y));
            }
        }

        actual.Props.Should().Equal(expected.Props);
        actual.PointsOfInterest.Should().Equal(expected.PointsOfInterest);
    }

    // Holds every chunk made off the test's thread until released.
    private sealed class HeldStage(ManualResetEventSlim release, int testThread) : IChunkStage
    {
        private Chunk2D? _chunk;
        private int _holding;

        public int Holding => Volatile.Read(ref _holding);

        public Chunk2D? Chunk => Volatile.Read(ref _chunk);

        public void Populate(Chunk2D chunk, ChunkContext context)
        {
            if (Environment.CurrentManagedThreadId == testThread)
            {
                return;
            }

            // The first worker's chunk is the one looked at.
            if (Interlocked.CompareExchange(ref _chunk, chunk, null) is null)
            {
                _ = Interlocked.Increment(ref _holding);
            }

            _ = release.Wait(s_timeout);
        }
    }
}
