// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Runs the network app and the world's tick loop together and turns how they ended into the process exit code
/// (audit TS-5): a failed tick stops the app, and the host exits non-zero so its supervisor restarts it. A listener whose
/// port is taken ends the run the same way.
/// </summary>
internal static class HostLifetime
{
    /// <summary>
    /// Starts <paramref name="tickRunner"/>, runs <paramref name="runApp"/> until <paramref name="stop"/> is cancelled
    /// (Ctrl+C, or the runner after a failed tick), then stops the ticks and waits for the runner's shutdown work.
    /// </summary>
    /// <param name="runApp">Runs the network app until the token is cancelled.</param>
    /// <param name="tickRunner">The world's tick runner, built with <c>stop.Cancel</c> as its stop callback.</param>
    /// <param name="stop">Stops both.</param>
    /// <param name="onPortTaken">Says which port is taken; called before the ticks stop.</param>
    /// <returns>
    /// The process exit code: the <see cref="WorldTickStopReason"/> of the run, or <see cref="BusyPortReport.ExitCode"/>
    /// when a port was taken and the run otherwise ended well.
    /// </returns>
    public static async Task<int> RunAsync(Func<CancellationToken, Task> runApp, WorldTickRunner tickRunner, CancellationTokenSource stop, Action? onPortTaken = null)
    {
        ArgumentNullException.ThrowIfNull(runApp);
        ArgumentNullException.ThrowIfNull(tickRunner);
        ArgumentNullException.ThrowIfNull(stop);
        bool portTaken = false;
        Task<WorldTickStopReason> ticks = tickRunner.RunAsync(stop.Token);
        try
        {
            await runApp(stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Expected when shutdown is requested by Ctrl+C, ParentProcessWatchdog, or a failed tick.
        }
        catch (ObjectDisposedException) when (stop.IsCancellationRequested)
        {
            // Nalix.Hosting's Bootstrap Console.CancelKeyPress handler disposes InstanceManager before
            // NetworkApplication.DeactivateAsync finishes waiting on TaskManager during Ctrl+C shutdown.
        }

        catch (SocketException refused) when (refused.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            portTaken = true;
            onPortTaken?.Invoke();
        }

        await stop.CancelAsync().ConfigureAwait(false);
        WorldTickStopReason outcome = await ticks.ConfigureAwait(false);
        return portTaken && outcome == WorldTickStopReason.Stopped ? BusyPortReport.ExitCode : (int)outcome;
    }
}
