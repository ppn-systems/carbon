// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Runtime.Composition.Parts;
using Carbon.Runtime.Launch.Settings;
using Carbon.Runtime.Lifecycle;
using Carbon.Runtime.Lifecycle.Operations;
using Carbon.Runtime.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Composition.Steps;

/// <summary>The last step: serves and ticks until the host is stopped.</summary>
internal static class RunStep
{
    /// <summary>Runs until the stop and returns how it ended.</summary>
    public static async Task<ServerExitCode> RunAsync(
        ServerNetwork network, WorldTickRunner ticks, ServerMonitoring monitoring, CancellationTokenSource stop, ILogger logger)
    {
        Task operations = OperationsLoop.RunAsync(
            monitoring.Countdown, monitoring.Status, monitoring.Heartbeat, monitoring.Backups, monitoring.Sweep, logger, stop.Token);
        ServerExitCode code = await ServerRun.RunAsync(
            network.RunAsync, ticks, stop, () => BusyPortReport.Write(logger, network.Ports), logger).ConfigureAwait(false);
        await operations.ConfigureAwait(false);

        // ADR-175 D4: its share comes after the others, and the stores are closed only after it.
        await monitoring.Backups.FinishAsync(ShutdownTimeouts.Backup).ConfigureAwait(false);

        // ADR-175 D6: the stop has cancelled it, so it has ended or ends at once.
        await monitoring.Sweep.Running.ConfigureAwait(false);
        return code;
    }
}
