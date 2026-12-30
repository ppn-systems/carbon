// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Host.Lifecycle;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The last save of a server is tried again, and its loss is told (ADR-128).</summary>
public sealed class ShutdownSaveTests
{
    [Fact]
    public void Defaults_AreFourTriesWithinFifteenSeconds()
    {
        ShutdownSave.FinalSaveAttempts.Should().Be(4);
        StopShares.LastSave.Should().Be(TimeSpan.FromSeconds(15));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task FinalSave_FailingFewerThanFourTimes_IsTriedAgainAndEndsCleanly(int failures)
    {
        FlakyLoop world = new() { Failures = failures };

        WorldTickStopReason outcome = await StopAsync(world, NullLogger<WorldTickRunner>.Instance).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.Stopped);
        world.Flushes.Should().Be(failures + 1);
    }

    [Fact]
    public async Task FinalSave_FailingFourTimes_ExitsNonZeroAndSaysWhatWasNotSaved()
    {
        FlakyLoop world = new() { Failures = int.MaxValue };
        ErrorLog log = new();

        WorldTickStopReason outcome = await StopAsync(world, log).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.SaveFailed);
        ((int)HostExitCodes.Of(outcome)).Should().Be(6);
        world.Flushes.Should().Be(4);
        log.Errors.Should().Contain("The world was not saved after 4 attempts: 3 characters and 2 chunks were not saved.");
    }

    [Fact]
    public async Task FinalSave_ThatHangs_GivesUpAtTheDeadline()
    {
        TaskCompletionSource never = new();
        FlakyLoop world = new() { Hang = never.Task };
        ErrorLog log = new();
        long started = Stopwatch.GetTimestamp();

        WorldTickStopReason outcome = await StopAsync(world, log, budget: TimeSpan.FromMilliseconds(200)).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.SaveFailed);
        Stopwatch.GetElapsedTime(started).Should().BeLessThan(TimeSpan.FromSeconds(10));
        world.Flushes.Should().Be(1, "a second save would only wait behind the first");
        log.Errors.Should().Contain(e => e.Contains("3 characters and 2 chunks were not saved", StringComparison.Ordinal));
        never.SetResult();
    }

    [Fact]
    public async Task FinalSave_OfARealWorldWhoseStoresAreDown_CountsItsCharactersAndChunks()
    {
        using SaveAtomicityFixture f = await SaveAtomicityFixture.CreateAsync().ConfigureAwait(true);
        _ = await f.JoinAsync(9911UL, "Alda", (0, f.Log, 10)).ConfigureAwait(true);
        f.PlaceChest();
        await f.TryFlushAsync().ConfigureAwait(true);
        f.World.CountUnsaved().Should().Be(new UnsavedWorldRows(0, 0));
        await f.MoveChestAsync(9911UL, take: false, bagSlot: 0, quantity: 4).ConfigureAwait(true);
        f.World.CountUnsaved().Should().Be(new UnsavedWorldRows(1, 1), "the bag and the chest are not collected yet");
        f.Power.WritesLeft = 0;
        ErrorLog log = new();

        WorldTickStopReason outcome = await StopAsync(f.World, log).ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.SaveFailed);
        log.Errors.Should().Contain("The world was not saved after 4 attempts: 1 characters and 1 chunks were not saved.");

        // The failed rows are still queued, so a later save writes them.
        f.Power.WritesLeft = int.MaxValue;
        await f.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        f.World.CountUnsaved().Should().Be(new UnsavedWorldRows(0, 0));
    }

    [Fact]
    public async Task FinalSave_WhileThePeriodicFriendAndGuildSaveHangs_StillSavesTheWorld()
    {
        using SaveAtomicityFixture f = await SaveAtomicityFixture.CreateAsync().ConfigureAwait(true);
        CharacterRecord alda = await f.JoinAsync(9912UL, "Alda", (0, f.Log, 10)).ConfigureAwait(true);
        f.PlaceChest();
        await f.TryFlushAsync().ConfigureAwait(true);
        TaskCompletionSource socialHangs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource never = new();
        WorldTickRunner runner = new(
            f.World,
            NullLogger<WorldTickRunner>.Instance,
            () => { },
            flushEveryTicks: 1,
            flushSocial: () =>
            {
                _ = socialHangs.TrySetResult();
                return never.Task;
            },
            lastSave: new ShutdownSave(f.World, NullLogger<WorldTickRunner>.Instance, TimeSpan.FromSeconds(6)));
        using CancellationTokenSource stop = new();
        Task<WorldTickStopReason> run = runner.RunAsync(stop.Token);
        await Eventually.CompletesAsync(socialHangs.Task, "the social flush starts").ConfigureAwait(true);

        // Changed after the periodic flush saved the world and stuck: only the final save can write it.
        WorldMutationOutcome move = await Eventually.CompletesAsync(f.World.StorageOf(9912UL)
            .SubmitChestTransferAsync(9912UL, f.ChestX, f.ChestY, 0, false, 0, 4, (ushort)f.Log)
            .AsTask(), "the save the shutdown waits for starts").ConfigureAwait(true);
        move.Status.Should().Be(OpStatus.Ok);
        await stop.CancelAsync().ConfigureAwait(true);
        WorldTickStopReason outcome = await Eventually.CompletesAsync(run, "the world runner stops").ConfigureAwait(true);

        outcome.Should().Be(WorldTickStopReason.Stopped);
        f.World.CountUnsaved().Should().Be(new UnsavedWorldRows(0, 0));
        (await f.SavedCountAsync(alda.Id, f.Log).ConfigureAwait(true)).Should().Be(6);
        (await f.SavedChestLogsAsync().ConfigureAwait(true)).Should().Be(4);
        never.SetResult();
    }

    // A token that is already cancelled is an orderly stop before the first tick.
    private static async Task<WorldTickStopReason> StopAsync(
        IWorldSimulationLoop world, ILogger<WorldTickRunner> log, TimeSpan? budget = null)
    {
        WorldTickRunner runner = new(
            world, log, () => { }, flushEveryTicks: null, lastSave: new ShutdownSave(world, log, budget, TimeSpan.FromMilliseconds(1)));
        using CancellationTokenSource stopped = new();
        await stopped.CancelAsync().ConfigureAwait(false);
        return await Eventually.CompletesAsync(runner.RunAsync(stopped.Token), "the world runner stops").ConfigureAwait(false);
    }

    private sealed class ErrorLog : ILogger<WorldTickRunner>
    {
        public List<string> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error)
            {
                this.Errors.Add(formatter(state, exception));
            }
        }
    }

    private sealed class FlakyLoop : IWorldSimulationLoop
    {
        public int Failures { get; init; }

        public Task? Hang { get; init; }

        public int Flushes { get; private set; }

        public ushort TickRate => 30;

        public ulong CurrentTick => 0UL;

        public void StepFixedTick()
        {
        }

        public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) =>
            ++this.Flushes <= this.Failures ? Task.FromException(new InvalidOperationException("store down")) : this.Hang ?? Task.CompletedTask;

        public UnsavedWorldRows CountUnsaved() => new(3, 2);

        public void FailPendingCommands()
        {
        }

        public bool StopBackgroundBuilds(TimeSpan timeout) => true;
    }
}
