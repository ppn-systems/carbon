// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Runtime.Lifecycle.Ticking;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The tick loop against a thread pool that has no thread to give.</summary>
// Runs alone: it takes every thread of the process's pool.
[Collection(PacketRegistryTestGroup.Name)]
public sealed class WorldClockPoolTests
{
    // Synchronous on purpose: an await would need a pool thread to go on.
    [Fact]
    public void RunAsync_WithEveryPoolThreadBlocked_GoesOnTicking()
    {
        ThreadPool.GetMinThreads(out int minWorkers, out int minPorts);
        ThreadPool.GetMaxThreads(out int maxWorkers, out int maxPorts);
        int workers = Environment.ProcessorCount;
        using ManualResetEventSlim release = new();
        using CountdownEvent left = new(workers);
        using CancellationTokenSource stop = new();
        CountingLoop world = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel, flushEveryTicks: int.MaxValue);
        Task<WorldTickStopReason>? run = null;
        try
        {
            ThreadPool.SetMinThreads(workers, minPorts).Should().BeTrue();
            ThreadPool.SetMaxThreads(workers, maxPorts).Should().BeTrue();
            for (int i = 0; i < workers; i++)
            {
                _ = ThreadPool.UnsafeQueueUserWorkItem(
                    static gates =>
                    {
                        _ = gates.release.Wait(TimeSpan.FromSeconds(60));
                        _ = gates.left.Signal();
                    },
                    (release, left),
                    preferLocal: false);
            }

            SpinWait.SpinUntil(
                static () =>
                {
                    ThreadPool.GetAvailableThreads(out int free, out _);
                    return free == 0;
                },
                TimeSpan.FromSeconds(30)).Should().BeTrue("the pool has no thread left");

            run = runner.RunAsync(stop.Token);

            SpinWait.SpinUntil(() => world.CurrentTick >= 10UL, TimeSpan.FromSeconds(20)).Should().BeTrue("the ticks need no pool thread");
        }
        finally
        {
            stop.Cancel();
            release.Set();
            _ = ThreadPool.SetMaxThreads(maxWorkers, maxPorts);
            _ = ThreadPool.SetMinThreads(minWorkers, minPorts);
        }

        left.Wait(TimeSpan.FromSeconds(30)).Should().BeTrue("the pool's threads are given back");
        SpinWait.SpinUntil(() => run!.IsCompleted, TimeSpan.FromSeconds(30)).Should().BeTrue("the run ends once stopped");
    }

    private sealed class CountingLoop : IWorldSimulationLoop
    {
        private int _ticks;

        public ushort TickRate => 30;

        public ulong CurrentTick => (ulong)Volatile.Read(ref _ticks);

        public void StepFixedTick() => _ = Interlocked.Increment(ref _ticks);

        public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => Task.CompletedTask;

        public UnsavedWorldRows CountUnsaved() => default;

        public void FailPendingCommands()
        {
        }

        public bool StopBackgroundBuilds(TimeSpan timeout) => true;
    }
}
