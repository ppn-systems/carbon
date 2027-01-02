// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Runtime.Lifecycle.LocalWorld;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>When the ticks of a world are due, on a clock the test moves only as far as the tick loop waits or stalls.</summary>
public sealed class WorldClockTests
{
    private const int Rate = 30;

    [Fact]
    public async Task RunAsync_ForAMinute_RunsEveryTickOnTime()
    {
        Run run = await Run.ForAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(true);

        run.World.Starts.Should().HaveCount(1800);
        run.World.Starts[^1].Should().Be(TimeSpan.FromSeconds(60));
        run.Report.Lost.Should().Be(0);
        run.Report.LateMaxMs.Should().Be(0);
        run.World.OwnThread.Should().BeTrue("one thread runs every tick, and it is not the pool's");
    }

    [Fact]
    public async Task RunAsync_AfterAStallOf150Milliseconds_MakesEveryTickUp()
    {
        Run run = await Run.ForAsync(TimeSpan.FromSeconds(2), stallTick: 10, stall: TimeSpan.FromMilliseconds(150)).ConfigureAwait(true);

        run.World.Starts.Should().HaveCount(60);
        run.Report.Lost.Should().Be(0);
        TimeSpan resumed = run.World.Starts[9] + TimeSpan.FromMilliseconds(150);
        run.World.Starts.Skip(10).Take(4).Should().AllBeEquivalentTo(resumed, "the four due ticks run back to back");
        run.World.Starts[14].Should().BeGreaterThan(resumed);
        run.Report.LateMaxMs.Should().BeApproximately(150 - (1000.0 / Rate), 0.01);
    }

    [Fact]
    public async Task RunAsync_AfterAStallOfTwoSeconds_CatchesUpFiveAndReportsTheRestLost()
    {
        Run run = await Run.ForAsync(TimeSpan.FromSeconds(4), stallTick: 10, stall: TimeSpan.FromSeconds(2)).ConfigureAwait(true);

        run.Report.Lost.Should().Be(55);
        run.World.Starts.Should().HaveCount(120 - 55);
        TimeSpan resumed = run.World.Starts[9] + TimeSpan.FromSeconds(2);
        run.World.Starts.Count(at => at == resumed).Should().Be(WorldTickRunner.MaxCatchUp);
    }

    [Fact]
    public async Task RunAsync_WhenTheClockJumpsWhilePaused_OwesNothing()
    {
        WorldPause pause = new(() => 1, () => false, NullLogger.Instance);
        pause.Request(paused: true);
        bool jumped = false;

        // Paused, asleep from the first second until the twelfth, asked to go on as it wakes, then one more second.
        Run run = await Run.ForAsync(
            TimeSpan.FromSeconds(13),
            pause: pause,
            beforeWait: (elapsed, clock) =>
            {
                if (!jumped && elapsed >= TimeSpan.FromSeconds(1))
                {
                    jumped = true;
                    clock.Advance(TimeSpan.FromSeconds(11));
                    pause.Request(paused: false);
                }
            }).ConfigureAwait(true);

        run.Report.Lost.Should().Be(0);
        run.World.Starts.Skip(2).Should().OnlyHaveUniqueItems("nothing is caught up after a pause");
        run.World.Starts.Count.Should().BeInRange(30, 34);
    }

    /// <summary>One run of the tick loop from its start to a time.</summary>
    private sealed record Run(StallingLoop World, TickReport Report)
    {
        public static async Task<Run> ForAsync(
            TimeSpan length,
            int stallTick = 0,
            TimeSpan stall = default,
            WorldPause? pause = null,
            Action<TimeSpan, ManualClock>? beforeWait = null)
        {
            ManualClock clock = new();
            DateTimeOffset start = clock.Now;
            StallingLoop world = new(clock, stallTick, stall);
            TickStatistics statistics = new(Rate, clock);
            using CancellationTokenSource stop = new();
            WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel, flushEveryTicks: int.MaxValue)
            {
                Statistics = statistics,
                Pause = pause,
                Time = clock,
                Wait = (delay, _) =>
                {
                    beforeWait?.Invoke(clock.Now - start, clock);

                    // The wait that would pass the end of the run ends it instead.
                    if (clock.Now + delay - start > length)
                    {
                        stop.Cancel();
                        return;
                    }

                    clock.Advance(delay);
                },
            };

            _ = await Eventually.CompletesAsync(runner.RunAsync(stop.Token), "the run reaches its end").ConfigureAwait(false);
            return new Run(world, statistics.Report());
        }
    }

    /// <summary>A world that notes when each tick starts, and whose one tick takes long.</summary>
    private sealed class StallingLoop(ManualClock clock, int stallTick, TimeSpan stall) : IWorldSimulationLoop
    {
        private readonly DateTimeOffset _start = clock.Now;
        private int _thread;

        public List<TimeSpan> Starts { get; } = [];

        public bool OwnThread { get; private set; } = true;

        public ushort TickRate => Rate;

        public ulong CurrentTick => (ulong)this.Starts.Count;

        public void StepFixedTick()
        {
            _thread = _thread == 0 ? Environment.CurrentManagedThreadId : _thread;
            this.OwnThread &= !Thread.CurrentThread.IsThreadPoolThread && _thread == Environment.CurrentManagedThreadId;
            this.Starts.Add(clock.Now - _start);
            if (this.Starts.Count == stallTick)
            {
                clock.Advance(stall);
            }
        }

        public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => Task.CompletedTask;

        public UnsavedWorldRows CountUnsaved() => default;

        public void FailPendingCommands()
        {
        }

        public bool StopBackgroundBuilds(TimeSpan timeout) => true;
    }
}
