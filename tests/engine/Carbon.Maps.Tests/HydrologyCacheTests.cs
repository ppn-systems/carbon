// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Maps.Generators;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;
using Carbon.Maps.Hydrology.Rivers;

namespace Carbon.Maps.Tests;

/// <summary>
/// ADR-045 D7, D9 and D10: each world's river network caches its own regions, keeps the regions its players are near,
/// builds them without the world's locks, and stops its background builds cleanly. Runs in the generation group, so
/// the thread-pool timing of other tests cannot stretch the background builds past the waits below.
/// </summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class HydrologyCacheTests
{
    private const ulong Seed = 4242UL;
    private const float Frequency = 0.0008f;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public void GetDistance_TwoWorldsWithTheSameSeed_KeepTheirOwnRegions()
    {
        RiverNetwork first = Create(maxCachedRegions: 128);
        RiverNetwork second = Create(maxCachedRegions: 3);

        _ = first.GetDistance(RegionCentre(40), RegionCentre(0));
        _ = second.GetDistance(RegionCentre(40), RegionCentre(0));
        for (int rx = 41; rx <= 60; rx++)
        {
            _ = second.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        _ = first.GetDistance(RegionCentre(40), RegionCentre(0));

        first.Regions.RegionBuilds.Should().Be(1, "the first world's region stays cached, however the second world trims its own");
        second.Regions.RegionBuilds.Should().Be(21, "the second world builds its own regions instead of reading the first's");
    }

    [Fact]
    public void GetDistance_MoreRegionsThanTheBound_KeepsTheRegionAPlayerIsNear()
    {
        RiverNetwork network = Create(maxCachedRegions: 3);
        Prewarm(network, RegionCentre(60), stream: 7UL);
        int builds = network.Regions.RegionBuilds;

        for (int rx = 61; rx <= 100; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        _ = network.GetDistance(RegionCentre(60), RegionCentre(0));
        network.Regions.RegionBuilds.Should().Be(builds + 40, "the pinned region is read from the cache, not built again");
    }

    [Fact]
#pragma warning disable xUnit1031 // Blocking is the subject: the pool stays full while this thread watches the build.
    public void GetDistance_EveryPoolThreadBusy_StillBuildsTheRegion()
    {
        // A region build holds its cache entry, and the pool threads can all be waiting for exactly that entry.
        RiverNetwork network = Create(maxCachedRegions: 3);
        ThreadPool.GetMinThreads(out int minWorkers, out int minIo);
        ThreadPool.GetMaxThreads(out int maxWorkers, out int maxIo);
        int workers = Math.Max(Environment.ProcessorCount, 4);
        TaskCompletionSource release = new();
        try
        {
            ThreadPool.SetMinThreads(workers, minIo).Should().BeTrue();
            ThreadPool.SetMaxThreads(workers, maxIo).Should().BeTrue();
            for (int i = 0; i < workers; i++)
            {
                _ = ThreadPool.UnsafeQueueUserWorkItem(static gate => gate.Task.Wait(), release, preferLocal: false);
            }

            TaskCompletionSource probe = new();
            _ = ThreadPool.UnsafeQueueUserWorkItem(static ran => ran.SetResult(), probe, preferLocal: false);
            probe.Task.Wait(TimeSpan.FromMilliseconds(500)).Should().BeFalse("the pool is meant to be full");

            // Not a pool thread: its own queue cannot run what it waits for.
            Thread build = new(() => _ = network.GetDistance(RegionCentre(40), RegionCentre(0))) { IsBackground = true };
            build.Start();

            build.Join(s_timeout).Should().BeTrue("the build does not need a free pool thread");
        }
        finally
        {
            release.SetResult();
            _ = ThreadPool.SetMaxThreads(maxWorkers, maxIo);
            _ = ThreadPool.SetMinThreads(minWorkers, minIo);
        }
    }
#pragma warning restore xUnit1031

    [Fact]
    public void ReleaseStream_ThePlayerLeft_LetsItsRegionBeTrimmed()
    {
        RiverNetwork network = Create(maxCachedRegions: 3);
        Prewarm(network, RegionCentre(60), stream: 7UL);
        network.ReleaseStream(7UL);

        for (int rx = 61; rx <= 61 + RiverRegionCache.PinMargin; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        int builds = network.Regions.RegionBuilds;
        _ = network.GetDistance(RegionCentre(60), RegionCentre(0));
        network.Regions.RegionBuilds.Should().Be(builds + 1, "once released, the region is trimmed like any other");
    }

    [Fact]
    public void Prewarm_PlayersSpreadPastTheBound_GrowsTheBoundToHoldEveryPinnedRegion()
    {
        // Two players ten regions apart pin 3 x 3 regions each, 18 in all, against a bound of 3.
        RiverNetwork network = Create(maxCachedRegions: 3);
        int radius = RiverNetwork.RegionSize;
        Prewarm(network, RegionCentre(70), stream: 1UL, radius);
        Prewarm(network, RegionCentre(80), stream: 2UL, radius);
        int builds = network.Regions.RegionBuilds;

        for (int rx = 100; rx <= 130; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        int afterOthers = network.Regions.RegionBuilds;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                _ = network.GetDistance(RegionCentre(70 + dx), RegionCentre(dy));
                _ = network.GetDistance(RegionCentre(80 + dx), RegionCentre(dy));
            }
        }

        builds.Should().Be(18);
        network.Regions.RegionBuilds.Should().Be(afterOthers, "none of the 18 pinned regions was trimmed");
        network.Regions.CachedRegions.Should().BeGreaterThanOrEqualTo(18);
    }

    [Fact]
    public void Prewarm_PlayersSharingRegions_CountThemOnce()
    {
        // ADR-045 D7: ten players on the same 3 x 3 regions pin nine, not ninety.
        RiverNetwork network = Create(maxCachedRegions: 3);
        for (ulong stream = 1; stream <= 10; stream++)
        {
            Prewarm(network, RegionCentre(70), stream, RiverNetwork.RegionSize);
        }

        for (int rx = 100; rx < 110 + RiverRegionCache.PinMargin; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        network.Regions.CachedRegions.Should().Be(9 + RiverRegionCache.PinMargin, "the nine pinned regions plus the margin");
    }

    [Fact]
    public void GetDistance_PinnedRegionsFillTheBound_StillKeepsARegionJustStreamedIn()
    {
        // The bound grows past the pinned regions by a margin, so the region a player is about to walk into is not
        // trimmed by the next insert just because the pins fill the plain bound.
        RiverNetwork network = Create(maxCachedRegions: 3);
        int radius = RiverNetwork.RegionSize;
        Prewarm(network, RegionCentre(70), stream: 1UL, radius);
        Prewarm(network, RegionCentre(80), stream: 2UL, radius);

        for (int rx = 90; rx < 100; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        int builds = network.Regions.RegionBuilds;
        for (int rx = 90; rx < 100; rx++)
        {
            _ = network.GetDistance(RegionCentre(rx), RegionCentre(0));
        }

        network.Regions.RegionBuilds.Should().Be(builds, "ten unpinned regions fit in the margin above the 18 pinned ones, so none was trimmed");
    }

    [Fact]
    public void PrewarmHydrology_WhileTheWorldGateIsHeld_StillCompletesItsBuilds()
    {
        // ADR-045 D9: a background build never takes the world's locks, so it finishes while the tick holds them.
        ChunkWorld2D world = new(new ProceduralWorldGenerator(Seed), tileSize: 32f);
        RiverNetwork rivers = ((ProceduralWorldGenerator)world.Generator).Rivers;
        bool started;
        bool finished;
        lock (world.Gate)
        {
            world.Generator.PrewarmHydrology(RegionCentre(90), RegionCentre(90), RiverNetwork.RegionSize, stream: 3UL);
            started = rivers.Regions.PendingBuilds > 0;
            finished = SpinWait.SpinUntil(() => rivers.Regions.PendingBuilds == 0, s_timeout);
        }

        started.Should().BeTrue("the prewarm started background builds");
        finished.Should().BeTrue("the builds completed while this thread held the world gate");
        rivers.Regions.RegionBuilds.Should().Be(9);
    }

    [Fact]
    public void Prewarm_ColdThreeByThree_RunsTwoBuildsAtOnceNearestFirst()
    {
        using GatedTerrain terrain = new(new ElevationStage(Seed, Frequency));
        RiverNetwork network = new(Seed, terrain, maxCachedRegions: 128);
        try
        {
            PrewarmThreeByThree(network, region: 200, stream: 1UL);

            network.Regions.RunningWorkers.Should().Be(2);
            SpinWait.SpinUntil(() => network.Regions.RegionBuilds == 2, s_timeout).Should().BeTrue("two builds start");
            network.Regions.IsQueued(200, 200).Should().BeFalse("the region the player stands in is built first");
            network.Regions.IsQueued(199, 199).Should().BeTrue("a corner is farther than a side");
            network.Regions.IsQueued(201, 201).Should().BeTrue("a corner is farther than a side");
            network.Regions.PendingBuilds.Should().Be(9);
        }
        finally
        {
            terrain.Open();
        }

        SpinWait.SpinUntil(() => network.Regions.PendingBuilds == 0, s_timeout).Should().BeTrue("the queue drains");
        network.Regions.RegionBuilds.Should().Be(9);
    }

    [Fact]
    public void Prewarm_UnpinnedWhileQueuedAndPinnedAgain_DropsItThenBuildsItInTheBackground()
    {
        using GatedTerrain terrain = new(new ElevationStage(Seed, Frequency));
        RiverNetwork network = new(Seed, terrain, maxCachedRegions: 128);
        try
        {
            PrewarmThreeByThree(network, region: 200, stream: 1UL);
            SpinWait.SpinUntil(() => network.Regions.RegionBuilds == 2, s_timeout).Should().BeTrue("two builds start");

            PrewarmThreeByThree(network, region: 400, stream: 1UL);
            network.Regions.PendingBuilds.Should().Be(2 + 9, "the seven queued regions nobody pins are dropped");
            network.Regions.CachedRegions.Should().Be(2 + 9);

            network.ReleaseStream(1UL);
            network.Regions.PendingBuilds.Should().Be(2, "a player who left wants nothing");
            network.Regions.CachedRegions.Should().Be(2);

            PrewarmThreeByThree(network, region: 200, stream: 1UL);
            network.Regions.PendingBuilds.Should().Be(9);
            network.Regions.IsQueued(199, 199).Should().BeTrue("a dropped region is queued again");
        }
        finally
        {
            terrain.Open();
        }

        SpinWait.SpinUntil(() => network.Regions.PendingBuilds == 0, s_timeout).Should().BeTrue("the queue drains");
        network.Regions.RegionBuilds.Should().Be(9, "no dropped region was built");
        _ = network.GetDistance(RegionCentre(199), RegionCentre(199));
        network.Regions.RegionBuilds.Should().Be(9, "the corner was built in the background");
    }

    [Fact]
    public void GetDistance_QueuedRegion_IsBuiltByTheCallerAndLeavesTheQueue()
    {
        // Land from region 300 on passes the gate: the caller's build there, and the pool threads helping it, go through
        // while the workers wait, far enough away to share no relief block with it.
        using GatedTerrain terrain = new(new ElevationStage(Seed, Frequency), openFromX: RegionCentre(300));
        RiverNetwork network = new(Seed, terrain, maxCachedRegions: 128);
        try
        {
            PrewarmThreeByThree(network, region: 200, stream: 1UL);
            SpinWait.SpinUntil(() => network.Regions.RegionBuilds == 2, s_timeout).Should().BeTrue("two builds start");
            network.Prewarm(RegionCentre(400), RegionCentre(400), radiusTiles: 0, stream: 2UL);
            network.Regions.IsQueued(400, 400).Should().BeTrue("both workers are busy");

            _ = network.GetDistance(RegionCentre(400), RegionCentre(400));

            network.Regions.IsQueued(400, 400).Should().BeFalse("the caller took it");
            network.Regions.RegionBuilds.Should().Be(3);
        }
        finally
        {
            terrain.Open();
        }

        SpinWait.SpinUntil(() => network.Regions.PendingBuilds == 0, s_timeout).Should().BeTrue("the queue drains");
        network.Regions.RegionBuilds.Should().Be(10, "the region the caller built is not built again");
    }

    [Fact]
    public void StopBackgroundBuilds_WithBuildsQueuedAndRunning_StopsThemAllAndLeavesNoUnobservedException()
    {
        // ADR-045 D10. A task that faulted and was never observed is raised when it is collected. Only the failures of
        // this cache count, so a task of anything else in the process cannot fail the test.
        ConcurrentQueue<Exception> unobserved = [];
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            foreach (Exception failure in e.Exception.InnerExceptions.Where(IsOfThisCache))
            {
                unobserved.Enqueue(failure);
            }
        }

        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            StopWithBuildsQueuedAndRunning();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            unobserved.Should().BeEmpty("the network observes each of its builds itself");
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }
    }

    private static bool IsOfThisCache(Exception failure) =>
        failure.StackTrace?.Contains(typeof(RiverRegionCache).FullName!, StringComparison.Ordinal) == true;

    // Kept out of the test so that nothing still holds the network's tasks when they are collected.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void StopWithBuildsQueuedAndRunning()
    {
        // Every build waits at the gate, so two run and the other seven of the three by three are queued at the stop.
        using GatedTerrain terrain = new(new ElevationStage(Seed, Frequency));
        try
        {
            RiverNetwork network = new(Seed, terrain, maxCachedRegions: 128);
            PrewarmThreeByThree(network, region: 200, stream: 1UL);
            SpinWait.SpinUntil(() => network.Regions.RegionBuilds == 2, s_timeout).Should().BeTrue("two builds start");
            network.Regions.PendingBuilds.Should().Be(9);

            network.StopBackgroundBuilds(TimeSpan.Zero).Should().BeFalse("the running builds are still at the gate");
            network.Regions.PendingBuilds.Should().Be(2, "the queued builds are dropped");
            terrain.Open();

            network.StopBackgroundBuilds(s_timeout).Should().BeTrue();
            network.Regions.PendingBuilds.Should().Be(0);
            network.Regions.RegionBuilds.Should().Be(2, "no build that had not started is started after the stop");
        }
        finally
        {
            terrain.Open();
        }
    }

    // The relief the builds route over, held back until the test opens it.
    private sealed class GatedTerrain(IRoutingTerrain relief, int openFromX = int.MaxValue) : IRoutingTerrain, IDisposable
    {
        private readonly ManualResetEventSlim _open = new();

        public float SampleRoutingElevation(int worldX, int worldY)
        {
            if (worldX < openFromX)
            {
                _ = _open.Wait(s_timeout);
            }

            return relief.SampleRoutingElevation(worldX, worldY);
        }

        public void Open() => _open.Set();

        public void Dispose() => _open.Dispose();
    }

    private static RiverNetwork Create(int maxCachedRegions) =>
        new(Seed, new ElevationStage(Seed, Frequency), maxCachedRegions);

    // Prewarms around a region centre and waits for its background builds.
    private static void Prewarm(RiverNetwork network, int centreX, ulong stream, int radius = 0)
    {
        network.Prewarm(centreX, RegionCentre(0), radius, stream);
        SpinWait.SpinUntil(() => network.Regions.PendingBuilds == 0, s_timeout).Should().BeTrue("the prewarm builds finish");
    }

    // The nine regions around one, on the diagonal of the world; their builds are not waited for.
    private static void PrewarmThreeByThree(RiverNetwork network, int region, ulong stream) =>
        network.Prewarm(RegionCentre(region), RegionCentre(region), RiverNetwork.RegionSize, stream);

    private static int RegionCentre(int region) => (region * RiverNetwork.RegionSize) + (RiverNetwork.RegionSize / 2);
}
