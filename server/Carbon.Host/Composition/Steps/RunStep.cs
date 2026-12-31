// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Host.Launch.Settings;
using Carbon.Host.Lifecycle;
using Carbon.Host.Lifecycle.Operations;
using Carbon.Host.Lifecycle.Shutdown;
using Carbon.Host.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition.Steps;

/// <summary>The last step: serves and ticks until the host is stopped.</summary>
internal static class RunStep
{
    /// <summary>Runs until the stop and returns how it ended.</summary>
    public static async Task<HostExitCode> RunAsync(
        HostNetwork network, WorldTickRunner ticks, HostCommands commands, HostMonitoring monitoring, StopRequest stop, ILogger logger)
    {
        if (!network.LocalWorld)
        {
            commands.StartConsole(logger, stop.Token);
        }

        Task operations = OperationsLoop.RunAsync(
            monitoring.Countdown, monitoring.Status, monitoring.Heartbeat, monitoring.Backups, monitoring.Sweep, logger, stop.Token);
        HostExitCode code = await HostLifetime.RunAsync(
            network.RunAsync, ticks, stop.Source, () => BusyPortReport.Write(logger, network.Ports), logger).ConfigureAwait(false);
        await operations.ConfigureAwait(false);

        // ADR-175 D4: its share comes after the others, and the stores are closed only after it.
        await monitoring.Backups.FinishAsync(ShutdownTimeouts.Backup).ConfigureAwait(false);

        // ADR-175 D6: the stop has cancelled it, so it has ended or ends at once.
        await monitoring.Sweep.Running.ConfigureAwait(false);
        return code;
    }
}
