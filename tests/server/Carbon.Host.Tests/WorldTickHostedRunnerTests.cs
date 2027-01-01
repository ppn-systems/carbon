// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Runtime.Lifecycle;
using Carbon.Runtime.Lifecycle.Shutdown;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The host's tick runner, which owns the world's lifetime between start-up and shutdown.</summary>
public sealed class WorldTickHostedRunnerTests
{
    [Fact]
    public async Task RunAsync_OnShutdown_StopsTheGeneratorsBackgroundBuildsAfterTheLastFlush()
    {
        // ADR-045 D10: once no tick will run again, the world's background generation builds stop, and only then.
        RecordingLoop world = new();
        using CancellationTokenSource cts = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, cts.Cancel);

        Task<WorldTickStopReason> run = runner.RunAsync(cts.Token);
        world.WaitForTicks(3).Should().BeTrue("the runner ticks the world");
        await cts.CancelAsync().ConfigureAwait(true);
        (await run.ConfigureAwait(true)).Should().Be(WorldTickStopReason.Stopped);

        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
        world.Calls.Should().ContainSingle(c => c == "StopBackgroundBuilds");
    }

    [Fact]
    public async Task RunAsync_WhenATickThrows_StopsTheHostAfterAFinalFlushAndExitsNonZero()
    {
        // Audit TS-5: a failed tick ends the run, logs the tick and the exception, stops the host (so no player joins a
        // world that no longer ticks), still answers pending commands and flushes, and reports a non-zero exit code.
        RecordingLoop world = new() { ThrowOnTick = 3 };
        CapturingLogger logger = new();
        using CancellationTokenSource host = new();
        WorldTickRunner runner = new(world, logger, host.Cancel);

        WorldTickStopReason outcome = await runner.RunAsync(host.Token).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.Faulted);
        ((int)outcome).Should().NotBe(0, "the process exits non-zero so its supervisor restarts it");
        host.IsCancellationRequested.Should().BeTrue("the host is stopped");
        world.CurrentTick.Should().Be(3UL, "the world is never ticked again after a failed tick");
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
        logger.Critical.Should().ContainSingle().Which.Should().Match("World tick 3 failed*");
        logger.CriticalExceptions.Should().ContainSingle().Which.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task RunAsync_WhenATickThrowsAndTheFinalFlushFails_StillStopsTheHostAndExitsNonZero()
    {
        // The final flush is best effort: its failure is logged and does not hide the tick failure.
        RecordingLoop world = new() { ThrowOnTick = 2, FailFlush = true };
        using CancellationTokenSource host = new();
        WorldTickRunner runner = new(
            world, NullLogger<WorldTickRunner>.Instance, host.Cancel, flushEveryTicks: null, lastSave: new ShutdownSave(world, NullLogger<WorldTickRunner>.Instance, delay: TimeSpan.FromMilliseconds(1)));

        WorldTickStopReason outcome = await runner.RunAsync(host.Token).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.Faulted, "a lost save does not hide why the run ended");
        host.IsCancellationRequested.Should().BeTrue();
        world.Calls.Should().EndWith(
            ["FailPendingCommands", .. Enumerable.Repeat("FlushDirtyPersistence", 4), "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task HostLifetime_WhenATickThrows_StopsTheNetworkAppAndExitsOne()
    {
        // TS-5 end to end: the failed tick ends the app that would otherwise keep accepting players, and the host exits 1.
        RecordingLoop world = new() { ThrowOnTick = 3 };
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel);
        bool appStopped = false;

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            async ct =>
            {
                await Task.Delay(Timeout.Infinite, ct).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
                appStopped = true;
            },
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.Faulted);
        appStopped.Should().BeTrue("the network app ran until the failed tick stopped it");
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task HostLifetime_WhenTheAppStops_StopsTheTicksAndExitsZero()
    {
        RecordingLoop world = new();
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel);

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            _ => Task.Run(() => world.WaitForTicks(3)),
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.Stopped);
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task HostLifetime_WhenStopCancelsRunAppWithOperationCanceled_ExitsZero()
    {
        RecordingLoop world = new();
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel);

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            async ct =>
            {
                world.WaitForTicks(2);
                await stop.CancelAsync().ConfigureAwait(false);
                await Task.Delay(Timeout.Infinite, ct).ConfigureAwait(false);
            },
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.Stopped);
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task HostLifetime_WhenCtrlCTriggersObjectDisposedInRunApp_ExitsZero()
    {
        RecordingLoop world = new();
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel);

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            async ct =>
            {
                world.WaitForTicks(2);
                await stop.CancelAsync().ConfigureAwait(false);
                throw new ObjectDisposedException("System.String");
            },
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.Stopped);
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task RunAsync_WhenPeriodicFlushIsSlow_DoesNotBlockTicksAndIsAwaitedOnShutdown()
    {
        TaskCompletionSource firstFlushStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseFirstFlush = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int periodicFlushCalls = 0;
        RecordingLoop world = new()
        {
            OnFlushAsync = ct =>
            {
                if (ct.CanBeCanceled && Interlocked.Increment(ref periodicFlushCalls) == 1)
                {
                    _ = firstFlushStarted.TrySetResult();
                    return releaseFirstFlush.Task;
                }

                return Task.CompletedTask;
            },
        };
        using CancellationTokenSource cts = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, cts.Cancel, flushEveryTicks: 2);

        Task<WorldTickStopReason> run = runner.RunAsync(cts.Token);
        await Eventually.CompletesAsync(firstFlushStarted.Task, "the first flush starts").ConfigureAwait(true);

        // Even while the first flush is suspended, ticks must keep advancing without blocking or overlapping.
        world.WaitForTicks(6).Should().BeTrue("periodic DB flush must not stall fixed simulation ticks");
        periodicFlushCalls.Should().Be(1, "an in-flight flush prevents overlapping periodic flushes");

        await cts.CancelAsync().ConfigureAwait(true);
        await Task.Delay(50).ConfigureAwait(true);
        run.IsCompleted.Should().BeFalse("shutdown waits for the in-flight periodic flush before final flush");

        _ = releaseFirstFlush.TrySetResult();
        (await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true)).Should().Be(WorldTickStopReason.Stopped);
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task RunAsync_WhenAStoreWritesSynchronously_KeepsTickingWhileItSaves()
    {
        // SQLite does its work on the caller's thread, so the flush must not be the loop's.
        using ManualResetEventSlim saving = new();
        using ManualResetEventSlim release = new();
        RecordingLoop world = new()
        {
            OnFlushAsync = ct =>
            {
                if (ct.CanBeCanceled)
                {
                    saving.Set();
                    _ = release.Wait(TimeSpan.FromSeconds(20), CancellationToken.None);
                }

                return Task.CompletedTask;
            },
        };
        using CancellationTokenSource cts = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, cts.Cancel, flushEveryTicks: 2);

        Task<WorldTickStopReason> run = Task.Run(() => runner.RunAsync(cts.Token));
        saving.Wait(TimeSpan.FromSeconds(10)).Should().BeTrue();
        ulong before = world.CurrentTick;

        bool ticked = SpinWait.SpinUntil(() => world.CurrentTick >= before + 4, TimeSpan.FromSeconds(10));
        release.Set();
        await cts.CancelAsync().ConfigureAwait(true);
        _ = await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true);

        ticked.Should().BeTrue("the next tick does not wait for the disk");
    }

    [Fact]
    public async Task HostLifetime_WhenTheAppFailsInAnotherWay_StopsTheTicksSavesAndExitsOne()
    {
        RecordingLoop world = new();
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(world, NullLogger<WorldTickRunner>.Instance, stop.Cancel);

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            _ =>
            {
                world.WaitForTicks(2);
                throw new UnauthorizedAccessException("the system forbids this port");
            },
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.Faulted);
        stop.IsCancellationRequested.Should().BeTrue("the ticks are told to stop");
        world.Calls.Should().EndWith(["FailPendingCommands", "FlushDirtyPersistence", "StopBackgroundBuilds"]);
    }

    [Fact]
    public async Task HostLifetime_WhenTheLastSaveFails_ExitsSix()
    {
        RecordingLoop world = new() { FailFlush = true };
        using CancellationTokenSource stop = new();
        WorldTickRunner runner = new(
            world, NullLogger<WorldTickRunner>.Instance, stop.Cancel, flushEveryTicks: int.MaxValue, lastSave: new ShutdownSave(world, NullLogger<WorldTickRunner>.Instance, delay: TimeSpan.Zero));

        ServerExitCode exitCode = await Eventually.CompletesAsync(ServerRun.RunAsync(
            _ => throw new InvalidOperationException("the app fails too"),
            runner,
            stop,
            static () => { },
            NullLogger.Instance), "the world runner stops").ConfigureAwait(true);

        exitCode.Should().Be(ServerExitCode.SaveFailed, "a lost save is not hidden by why the run ended");
    }

    [Fact]
    public async Task RunAsync_AtAStop_EndsTicksAnswersCommandsSavesClosesSocialThenStopsBuilds()
    {
        RecordingLoop world = new();
        using CancellationTokenSource cts = new();
        WorldTickRunner runner = new(
            world,
            NullLogger<WorldTickRunner>.Instance,
            cts.Cancel,
            flushEveryTicks: int.MaxValue,
            closeSocial: () =>
            {
                world.Record("CloseSocial");
                return Task.CompletedTask;
            });

        Task<WorldTickStopReason> run = runner.RunAsync(cts.Token);
        world.WaitForTicks(2).Should().BeTrue();
        await cts.CancelAsync().ConfigureAwait(true);
        _ = await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true);

        world.Calls.Should().Equal("FailPendingCommands", "FlushDirtyPersistence", "CloseSocial", "StopBackgroundBuilds");
    }

    private sealed class CapturingLogger : ILogger<WorldTickRunner>
    {
        public List<string> Critical { get; } = [];

        public List<Exception?> CriticalExceptions { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Critical)
            {
                this.Critical.Add(formatter(state, exception));
                this.CriticalExceptions.Add(exception);
            }
        }
    }

    [Fact]
    public async Task RunAsync_WritesTheSocialSaves_WithEachPeriodicFlushAndAtShutdown()
    {
        RecordingLoop world = new();
        using CancellationTokenSource cts = new();
        int periodic = 0;
        int final = 0;
        WorldTickRunner runner = new(
            world,
            NullLogger<WorldTickRunner>.Instance,
            cts.Cancel,
            flushEveryTicks: 2,
            flushSocial: () =>
            {
                _ = Interlocked.Increment(ref periodic);
                return Task.CompletedTask;
            },
            closeSocial: () =>
            {
                final++;
                return Task.CompletedTask;
            });

        Task<WorldTickStopReason> run = runner.RunAsync(cts.Token);
        SpinWait.SpinUntil(() => Volatile.Read(ref periodic) > 0, TimeSpan.FromSeconds(30)).Should().BeTrue();
        final.Should().Be(0);
        await cts.CancelAsync().ConfigureAwait(true);
        _ = await run.ConfigureAwait(true);

        final.Should().Be(1);
    }

    private sealed class RecordingLoop : IWorldSimulationLoop
    {
        private readonly Lock _gate = new();
        private readonly List<string> _calls = [];
        private int _ticks;

        public ushort TickRate => 60;

        public ulong CurrentTick => (ulong)Volatile.Read(ref _ticks);

        public IReadOnlyList<string> Calls
        {
            get
            {
                lock (_gate)
                {
                    return [.. _calls];
                }
            }
        }

        /// <summary>Gets the tick whose step throws; 0 never throws.</summary>
        public int ThrowOnTick { get; init; }

        public bool WaitForTicks(int count) => SpinWait.SpinUntil(() => Volatile.Read(ref _ticks) >= count, TimeSpan.FromSeconds(30));

        public void StepFixedTick()
        {
            int tick = Interlocked.Increment(ref _ticks);
            if (tick == this.ThrowOnTick)
            {
                throw new InvalidOperationException($"tick {tick} failed");
            }
        }

        /// <summary>Gets a value indicating whether every flush throws.</summary>
        public bool FailFlush { get; init; }

        /// <summary>Optional hook controlling flush completion in tests.</summary>
        public Func<CancellationToken, Task>? OnFlushAsync { get; init; }

        public Task FlushDirtyPersistenceAsync(CancellationToken ct = default)
        {
            this.Record("FlushDirtyPersistence");
            if (this.OnFlushAsync is not null)
            {
                return this.OnFlushAsync(ct);
            }

            return this.FailFlush ? Task.FromException(new InvalidOperationException("store down")) : Task.CompletedTask;
        }

        public UnsavedWorldRows CountUnsaved() => new(3, 2);

        public void FailPendingCommands() => this.Record("FailPendingCommands");

        public bool StopBackgroundBuilds(TimeSpan timeout)
        {
            this.Record("StopBackgroundBuilds");
            return true;
        }

        public void Record(string call)
        {
            lock (_gate)
            {
                _calls.Add(call);
            }
        }
    }
}
