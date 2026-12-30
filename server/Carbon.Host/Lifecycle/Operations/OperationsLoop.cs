// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Commands;
using Carbon.Host.Lifecycle.Shutdown;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle.Operations;

/// <summary>Once a second, beside the tick: the stop countdown, the status reports, the heartbeat, the scheduled backup and the sweep.</summary>
internal static class OperationsLoop
{
    /// <summary>Runs until <paramref name="ct"/> is cancelled. A backup or a sweep that still runs then is the stop's to wait for.</summary>
    public static async Task RunAsync(
        StopCountdown countdown,
        ServerStatusReporter status,
        HeartbeatFile? heartbeat,
        DatabaseBackupService backups,
        FinishedBusinessSweep sweep,
        ILogger logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(countdown);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(backups);
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(logger);

        using PeriodicTimer timer = new(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                try
                {
                    countdown.Advance();
                    status.Step();
                    heartbeat?.Step();
                    backups.Step();
                    sweep.Step();
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    logger.LogError(ex, "A server operations step failed.");
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Orderly shutdown.
        }
    }
}
