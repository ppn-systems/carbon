// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Numerics;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-114: landmark sites are resolved ahead of the player off the streaming thread, without changing the world. Runs in
/// the generation group, so the thread-pool timing of other tests cannot stretch the background work past the waits.
/// </summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class SitePrewarmTests
{
    private const ulong Seed = 4242UL;
    private const float TileSize = 32f;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(120);

    [Fact]
    public void UpdateAroundPosition_AfterTheBackgroundSettles_ResolvesNoSiteOnTheStreamingThread()
    {
        ProceduralWorldGenerator generator = new(Seed);
        ChunkWorld2D world = new(generator, TileSize);
        ConcurrentBag<int> resolvers = [];
        generator.Landmarks.Resolving = (_, _) => resolvers.Add(Environment.CurrentManagedThreadId);
        int streaming = 0;
        int onStreamingThread = -1;
        int elsewhere = 0;

        // A thread of its own, so no background job can share its id.
        RunOnOwnThread(() =>
        {
            streaming = Environment.CurrentManagedThreadId;
            Walk(world, generator, 0);
            resolvers.Clear();

            // Forty chunks cross several sites of 320 tiles.
            for (int step = 1; step <= 40; step++)
            {
                Walk(world, generator, step);
            }

            onStreamingThread = resolvers.Count(id => id == streaming);
            elsewhere = resolvers.Count - onStreamingThread;
        });

        elsewhere.Should().BeGreaterThan(0, "the walk reaches sites that had not been resolved");
        onStreamingThread.Should().Be(0);
    }

    [Fact]
    public void PopulatedChunks_WithAndWithoutPrewarm_AreIdentical()
    {
        ProceduralWorldGenerator prewarmed = new(Seed);
        ProceduralWorldGenerator cold = new(Seed) { PrewarmsSites = false };
        ChunkWorld2D with = new(prewarmed, TileSize);
        ChunkWorld2D without = new(cold, TileSize);

        for (int step = 0; step <= 24; step += 3)
        {
            Walk(with, prewarmed, step);
            Walk(without, cold, step);
        }

        with.Chunks.Active.Length.Should().Be(without.Chunks.Active.Length);
        for (int i = 0; i < with.Chunks.Active.Length; i++)
        {
            Chunk2D a = with.Chunks.Active[i];
            Chunk2D b = without.Chunks.Active[i];
            a.Key.Should().Be(b.Key);
            for (int y = 0; y < Chunk2D.Size; y++)
            {
                for (int x = 0; x < Chunk2D.Size; x++)
                {
                    a.GetTile(x, y).Should().Be(b.GetTile(x, y));
                }
            }

            a.Props.Should().Equal(b.Props);
            a.PointsOfInterest.Should().Equal(b.PointsOfInterest);
        }
    }

    [Fact]
    public void StopBackgroundBuilds_WithSitesQueued_StopsThemAll()
    {
        ProceduralWorldGenerator generator = new(Seed);
        for (ulong stream = 1; stream <= 8; stream++)
        {
            generator.PrewarmSites((int)stream * 200, 0, chunkRadius: 4, stream);
        }

        generator.StopBackgroundBuilds(s_timeout).Should().BeTrue();

        generator.Sites.IsIdle.Should().BeTrue();
        generator.PrewarmSites(5000, 0, chunkRadius: 4, stream: 1);
        generator.Sites.IsIdle.Should().BeTrue("a stopped prewarmer takes no more work");
    }

    private static void Walk(ChunkWorld2D world, ProceduralWorldGenerator generator, int step)
    {
        float chunk = Chunk2D.Size * TileSize;
        world.UpdateAroundPosition(new Vector2((step + 0.5f) * chunk, 0.5f * chunk), chunkRadius: 2, evictionRadius: 8, stream: 1UL);
        SpinWait.SpinUntil(() => generator.Sites.IsIdle, s_timeout).Should().BeTrue("the background work settles");
    }

    private static void RunOnOwnThread(Action action)
    {
        Exception? failure = null;
        Thread thread = new(() => failure = Record.Exception(action));
        thread.Start();
        thread.Join();
        failure.Should().BeNull();
    }
}
