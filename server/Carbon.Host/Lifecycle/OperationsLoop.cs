// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>Once a second, beside the tick: the stop countdown, the status reports, the heartbeat and the scheduled backup.</summary>
internal static class OperationsLoop
{
    /// <summary>Runs until <paramref name="ct"/> is cancelled, then waits for a scheduled backup.</summary>
    public static async Task RunAsync(
        StopCountdown countdown,
        ServerStatusReporter status,
        HeartbeatFile? heartbeat,
        DatabaseBackupService backups,
        ILogger logger,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(countdown);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(backups);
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

        await backups.Scheduled.ConfigureAwait(false);
    }
}
