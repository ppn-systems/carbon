// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Host.Lifecycle;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Composition;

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
            monitoring.Countdown, monitoring.Status, monitoring.Heartbeat, monitoring.Backups, logger, stop.Token);
        HostExitCode code = await HostLifetime.RunAsync(
            network.RunAsync, ticks, stop.Source, () => BusyPortReport.Write(logger, network.Ports), logger).ConfigureAwait(false);
        await operations.ConfigureAwait(false);

        // ADR-175 D4: its share comes after the others, and the stores are closed only after it.
        await monitoring.Backups.FinishAsync(StopShares.Backup).ConfigureAwait(false);
        return code;
    }
}
