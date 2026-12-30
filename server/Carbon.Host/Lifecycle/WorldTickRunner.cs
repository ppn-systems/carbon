// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Primitives.Time;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Drives the authoritative fixed-tick simulation loop and periodic write-behind database flushes.
/// </summary>
internal sealed class WorldTickRunner
{
    private readonly IWorldSimulationLoop _world;
    private readonly ILogger<WorldTickRunner> _logger;
    private readonly Action _stopHost;
    private readonly TimeSpan _tickInterval;
    private readonly int _flushEveryTicks;
    private readonly Func<Task>? _flushSocial;
    private readonly Func<Task>? _closeSocial;

    /// <summary>How often the final save is tried.</summary>
    internal const int FinalSaveAttempts = 4;

    // The share of the budget a periodic flush still running is waited for.
    private const int PeriodicFlushShare = 3;

    // Doubled after each failure: 1, 2 and 4 s.
    private static readonly TimeSpan s_finalSaveDelay = TimeSpan.FromSeconds(1);

    private readonly TimeSpan _finalSaveBudget;
    private readonly TimeSpan _finalSaveDelay;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldTickRunner"/> class.
    /// </summary>
    /// <param name="world">The world to tick.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="stopHost">
    /// Stops the host (its network app) when a tick throws, so no player is accepted into a world that no longer ticks.
    /// </param>
    /// <param name="flushSocial">Writes the queued friend and guild saves beside each periodic flush.</param>
    /// <param name="closeSocial">Writes or gives up every queued friend and guild save at shutdown.</param>
    public WorldTickRunner(
        IWorldSimulationLoop world,
        ILogger<WorldTickRunner> logger,
        Action stopHost,
        Func<Task>? flushSocial = null,
        Func<Task>? closeSocial = null)
        : this(world, logger, stopHost, flushEveryTicks: null, flushSocial, closeSocial)
    {
    }

    internal WorldTickRunner(
        IWorldSimulationLoop world,
        ILogger<WorldTickRunner> logger,
        Action stopHost,
        int? flushEveryTicks,
        Func<Task>? flushSocial = null,
        Func<Task>? closeSocial = null,
        TimeSpan? finalSaveBudget = null,
        TimeSpan? finalSaveDelay = null)
    {
        _finalSaveBudget = finalSaveBudget ?? StopShares.LastSave;
        _finalSaveDelay = finalSaveDelay ?? s_finalSaveDelay;
        _flushSocial = flushSocial;
        _closeSocial = closeSocial;
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _stopHost = stopHost ?? throw new ArgumentNullException(nameof(stopHost));
        _tickInterval = TimeSpan.FromSeconds(1.0 / world.TickRate);
        _flushEveryTicks = flushEveryTicks is > 0 ? flushEveryTicks.Value : (int)SimulationTicks.Whole(10UL, world.TickRate);
    }

    /// <summary>Gets the pause of a local world; a server has none.</summary>
    public WorldPause? Pause { get; init; }

    /// <summary>Gets where each tick's time is recorded.</summary>
    public TickStatistics? Statistics { get; init; }

    /// <summary>
    /// Runs fixed simulation ticks until <paramref name="ct"/> is cancelled, then flushes dirty state. A tick that throws
    /// ends the run: it is logged with the tick number, the host is stopped, and the same shutdown work runs (pending
    /// commands answered, a best-effort final flush, background builds stopped). The world is never ticked again after
    /// a failed tick, because its state may be half-updated.
    /// </summary>
    /// <returns>
    /// <see cref="WorldTickStopReason.Faulted"/> after a failed tick; else <see cref="WorldTickStopReason.SaveFailed"/> when
    /// the final save failed, or <see cref="WorldTickStopReason.Stopped"/>.
    /// </returns>
    public async Task<WorldTickStopReason> RunAsync(CancellationToken ct)
    {
        WorldTickStopReason outcome = WorldTickStopReason.Stopped;
        PeriodicTimer timer = new(_tickInterval);
        using PeriodicTimer timerScope = timer;
        int ticksSinceFlush = 0;
        Task? activeFlush = null;

        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                TickVerdict verdict = this.Pause?.Next() ?? TickVerdict.Step;
                if (verdict == TickVerdict.Skip)
                {
                    continue;
                }

                long tickStarted = this.Statistics?.Timestamp() ?? 0L;
                _world.StepFixedTick();
                this.Statistics?.RecordTick(tickStarted);
                ticksSinceFlush++;

                // A pause saves once, as no period of a paused world counts towards the next save (ADR-199 D2).
                bool pausing = verdict == TickVerdict.StepAndSave;
                if (pausing || ticksSinceFlush >= _flushEveryTicks)
                {
                    ticksSinceFlush = 0;
                    if (pausing || activeFlush is null || activeFlush.IsCompleted)
                    {
                        // Off the loop's thread: a store that writes synchronously (SQLite) would hold the next tick.
                        activeFlush = Task.Run(() => this.RunPeriodicFlushAsync(ct), CancellationToken.None);
                    }
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Expected on orderly shutdown.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            outcome = WorldTickStopReason.Faulted;
            if (_logger.IsEnabled(LogLevel.Critical))
            {
                _logger.LogCritical(
                    ex,
                    "World tick {Tick} failed; stopping the host so its supervisor restarts it. Dirty state is flushed first, best effort.",
                    _world.CurrentTick);
            }

            _stopHost();
        }
        finally
        {
            // No more ticks will run: answer queued handler commands instead of leaving them waiting (ADR-017 D4).
            _world.FailPendingCommands();
            if (!await this.SaveForShutdownAsync(activeFlush).ConfigureAwait(false) && outcome == WorldTickStopReason.Stopped)
            {
                outcome = WorldTickStopReason.SaveFailed;
            }

            if (_closeSocial is not null)
            {
                await _closeSocial().ConfigureAwait(false);
            }

            // ADR-045 D10: no tick will need a region or road again, so the generator's background builds stop.
            if (!_world.StopBackgroundBuilds(StopShares.Builds))
            {
                _logger.LogWarning("World generation builds were still running {Timeout} after shutdown.", StopShares.Builds);
            }
        }

        return outcome;
    }

    // ADR-128: the last save has no later flush behind it, so it is tried again, and the exit code tells when it was lost.
    private async Task<bool> SaveForShutdownAsync(Task? periodicFlush)
    {
        long started = Stopwatch.GetTimestamp();
        using CancellationTokenSource deadline = new(_finalSaveBudget);
        TimeSpan delay = _finalSaveDelay;
        int attempts = 0;
        try
        {
            if (periodicFlush is not null)
            {
                // Waited for only a part of the budget: it may hang in a friend or guild save, which must not keep the
                // world from being saved. A world save still running makes the attempts wait their turn behind it.
                _ = await Task.WhenAny(periodicFlush, Task.Delay(_finalSaveBudget / PeriodicFlushShare, deadline.Token)).ConfigureAwait(false);
            }

            while (attempts < FinalSaveAttempts)
            {
                attempts++;
                try
                {
                    // The deadline ends the wait, not the save: a cancelled save could drop rows it had already collected.
                    await Task.Run(() => _world.FlushDirtyPersistenceAsync(CancellationToken.None), CancellationToken.None)
                        .WaitAsync(deadline.Token).ConfigureAwait(false);
                    if (_logger.IsEnabled(LogLevel.Information))
                    {
                        _logger.LogInformation(
                            "Final persistence flush completed in {Milliseconds:F0} ms.",
                            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                    }

                    return true;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException && !deadline.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Final persistence flush failed (attempt {Attempt} of {Attempts}).", attempts, FinalSaveAttempts);
                }

                if (attempts < FinalSaveAttempts)
                {
                    await Task.Delay(delay, deadline.Token).ConfigureAwait(false);
                    delay *= 2;
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException && deadline.IsCancellationRequested)
        {
            _logger.LogError(ex, "Final persistence flush did not finish within {Seconds} s.", _finalSaveBudget.TotalSeconds);
        }

        UnsavedWorldRows lost = _world.CountUnsaved();
        _logger.LogError(
            "The world was not saved after {Attempts} attempts: {Characters} characters and {Chunks} chunks were not saved.",
            attempts,
            lost.Characters,
            lost.Chunks);
        return false;
    }

    private async Task RunPeriodicFlushAsync(CancellationToken ct)
    {
        try
        {
            await _world.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Shutdown supersedes in-flight periodic flush; final flush runs synchronously next.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Periodic persistence flush failed; will retry on next interval.");
        }

        if (_flushSocial is not null)
        {
            await _flushSocial().ConfigureAwait(false);
        }
    }
}
