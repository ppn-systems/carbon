// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Primitives.Time;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle.Shutdown;
using Carbon.Runtime.Lifecycle.LocalWorld;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle.Ticking;

/// <summary>
/// Drives the authoritative fixed-tick simulation loop and periodic write-behind database flushes.
/// </summary>
/// <remarks>
/// Tick n is due at start + n / rate on the monotonic clock, so a late tick does not move the ones after it. The loop has a
/// thread of its own and does not wait for the shared pool. After a stall it runs at most <see cref="MaxCatchUp"/> of the
/// due ticks back to back and drops the rest. Catching up replays no input: the first of those ticks takes all that is
/// queued and the others move bodies on without one, so a stall can still leave the client a correction.
/// </remarks>
internal sealed class WorldTickRunner
{
    // Due ticks run back to back after a stall; older ones are dropped and counted as lost.
    internal const int MaxCatchUp = 5;

    private readonly IWorldSimulationLoop _world;
    private readonly ILogger _logger;
    private readonly Action _stopServer;
    private readonly int _flushEveryTicks;
    private readonly Func<Task>? _flushSocial;
    private readonly Func<Task>? _closeSocial;

    private readonly ShutdownSave _lastSave;

    // Written by the tick thread, read after it has ended.
    private Task? _activeFlush;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldTickRunner"/> class.
    /// </summary>
    /// <param name="world">The world to tick.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="stopServer">
    /// Stops the host (its network app) when a tick throws, so no player is accepted into a world that no longer ticks.
    /// </param>
    /// <param name="flushSocial">Writes the queued friend and guild saves beside each periodic flush.</param>
    /// <param name="closeSocial">Writes or gives up every queued friend and guild save at shutdown.</param>
    public WorldTickRunner(
        IWorldSimulationLoop world,
        ILogger logger,
        Action stopServer,
        Func<Task>? flushSocial = null,
        Func<Task>? closeSocial = null)
        : this(world, logger, stopServer, flushEveryTicks: null, flushSocial, closeSocial)
    {
    }

    internal WorldTickRunner(
        IWorldSimulationLoop world,
        ILogger logger,
        Action stopServer,
        int? flushEveryTicks,
        Func<Task>? flushSocial = null,
        Func<Task>? closeSocial = null,
        ShutdownSave? lastSave = null)
    {
        _flushSocial = flushSocial;
        _closeSocial = closeSocial;
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _stopServer = stopServer ?? throw new ArgumentNullException(nameof(stopServer));
        _flushEveryTicks = flushEveryTicks is > 0 ? flushEveryTicks.Value : (int)SimulationTicks.Whole(10UL, world.TickRate);
        _lastSave = lastSave ?? new ShutdownSave(world, logger);
    }

    /// <summary>Gets the pause of a local world; a server has none.</summary>
    public WorldPause? Pause { get; init; }

    /// <summary>Gets where each tick's time is recorded.</summary>
    public TickStatistics? Statistics { get; init; }

    /// <summary>Gets the clock the ticks are due on.</summary>
    internal TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>
    /// Gets how the tick thread waits for a tick to be due; ends early when the token is cancelled. A test moves its clock here.
    /// </summary>
    internal Action<TimeSpan, CancellationToken> Wait { get; init; } =
        static (delay, ct) => _ = ct.WaitHandle.WaitOne((int)Math.Ceiling(delay.TotalMilliseconds));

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
        long start = this.Time.GetTimestamp();

        try
        {
            // LongRunning gives the loop a thread of its own: it never waits for a free pool thread.
            await Task.Factory.StartNew(
                () => this.Loop(start, ct), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                .ConfigureAwait(false);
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

            _stopServer();
        }
        finally
        {
            // No more ticks will run: answer queued handler commands instead of leaving them waiting (ADR-017 D4).
            _world.FailPendingCommands();
            if (!await _lastSave.SaveAsync(_activeFlush).ConfigureAwait(false) && outcome == WorldTickStopReason.Stopped)
            {
                outcome = WorldTickStopReason.SaveFailed;
            }

            if (_closeSocial is not null)
            {
                await _closeSocial().ConfigureAwait(false);
            }

            // ADR-045 D10: no tick will need a region or road again, so the generator's background builds stop.
            if (!_world.StopBackgroundBuilds(ShutdownTimeouts.Builds))
            {
                _logger.LogWarning("World generation builds were still running {Timeout} after shutdown.", ShutdownTimeouts.Builds);
            }
        }

        return outcome;
    }

    private void Loop(long start, CancellationToken ct)
    {
        Thread.CurrentThread.Name = "world-tick";
        long next = 1;
        int ticksSinceFlush = 0;
        TickVerdict verdict = TickVerdict.Step;
        while (!ct.IsCancellationRequested)
        {
            long now = this.Time.GetTimestamp();
            long due = this.DueAt(start, next);
            if (now < due)
            {
                this.Wait(this.Time.GetElapsedTime(now, due), ct);
                continue;
            }

            long latest = this.LatestDue(start, now);
            if (verdict == TickVerdict.Skip)
            {
                // A paused world builds up no debt, even when the machine slept through the pause.
                next = latest;
            }
            else if (latest - next >= MaxCatchUp)
            {
                long dropped = latest - next + 1 - MaxCatchUp;
                this.Statistics?.RecordLost(dropped);
                next += dropped;
            }

            due = this.DueAt(start, next);
            next++;
            verdict = this.Pause?.Next() ?? TickVerdict.Step;
            if (verdict == TickVerdict.Skip)
            {
                continue;
            }

            TimeSpan late = this.Time.GetElapsedTime(due);
            long tickStarted = this.Statistics?.Timestamp() ?? 0L;
            _world.StepFixedTick();
            this.Statistics?.RecordTick(tickStarted, late);
            ticksSinceFlush++;

            // A pause saves once, as no period of a paused world counts towards the next save (ADR-199 D2).
            bool pausing = verdict == TickVerdict.StepAndSave;
            if (pausing || ticksSinceFlush >= _flushEveryTicks)
            {
                ticksSinceFlush = 0;
                if (pausing || _activeFlush is null || _activeFlush.IsCompleted)
                {
                    // Off the loop's thread: a store that writes synchronously (SQLite) would hold the next tick.
                    _activeFlush = this.StartFlushAsync(ct);
                }
            }
        }
    }

    // Apart from the loop, so that a tick without a save allocates no closure.
    private Task StartFlushAsync(CancellationToken ct) => Task.Run(() => this.RunPeriodicFlushAsync(ct), CancellationToken.None);

    private long DueAt(long start, long tick) => start + (long)((Int128)tick * this.Time.TimestampFrequency / _world.TickRate);

    // The last tick whose DueAt is not after now.
    private long LatestDue(long start, long now) =>
        (long)((((Int128)(now - start + 1) * _world.TickRate) - 1) / this.Time.TimestampFrequency);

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
