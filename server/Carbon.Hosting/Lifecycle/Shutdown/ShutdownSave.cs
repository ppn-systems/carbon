// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Hosting.Launch.Settings;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Lifecycle.Shutdown;

/// <summary>The last save of a stopping world, tried again within its budget (ADR-128).</summary>
internal sealed class ShutdownSave(
    IWorldSimulationLoop world,
    ILogger logger,
    TimeSpan? budget = null,
    TimeSpan? delay = null)
{
    /// <summary>How often the final save is tried.</summary>
    internal const int FinalSaveAttempts = 4;

    // The share of the budget a periodic flush still running is waited for.
    private const int PeriodicFlushShare = 3;

    // Doubled after each failure: 1, 2 and 4 s.
    private static readonly TimeSpan s_firstDelay = TimeSpan.FromSeconds(1);

    private readonly TimeSpan _budget = budget ?? ShutdownTimeouts.LastSave;
    private readonly TimeSpan _delay = delay ?? s_firstDelay;

    // ADR-128: the last save has no later flush behind it, so it is tried again, and the exit code tells when it was lost.
    /// <returns>Whether the world was saved.</returns>
    public async Task<bool> SaveAsync(Task? periodicFlush)
    {
        long started = Stopwatch.GetTimestamp();
        using CancellationTokenSource deadline = new(_budget);
        TimeSpan delay = _delay;
        int attempts = 0;
        try
        {
            if (periodicFlush is not null)
            {
                // Waited for only a part of the budget: it may hang in a friend or guild save, which must not keep the
                // world from being saved. A world save still running makes the attempts wait their turn behind it.
                _ = await Task.WhenAny(periodicFlush, Task.Delay(_budget / PeriodicFlushShare, deadline.Token)).ConfigureAwait(false);
            }

            while (attempts < FinalSaveAttempts)
            {
                attempts++;
                try
                {
                    // The deadline ends the wait, not the save: a cancelled save could drop rows it had already collected.
                    await Task.Run(() => world.FlushDirtyPersistenceAsync(CancellationToken.None), CancellationToken.None)
                        .WaitAsync(deadline.Token).ConfigureAwait(false);
                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        logger.LogInformation(
                            "Final persistence flush completed in {Milliseconds:F0} ms.",
                            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                    }

                    return true;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException && !deadline.IsCancellationRequested)
                {
                    logger.LogError(ex, "Final persistence flush failed (attempt {Attempt} of {Attempts}).", attempts, FinalSaveAttempts);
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
            logger.LogError(ex, "Final persistence flush did not finish within {Seconds} s.", _budget.TotalSeconds);
        }

        UnsavedWorldRows lost = world.CountUnsaved();
        logger.LogError(
            "The world was not saved after {Attempts} attempts: {Characters} characters and {Chunks} chunks were not saved.",
            attempts,
            lost.Characters,
            lost.Chunks);
        return false;
    }
}
