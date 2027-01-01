// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Runtime.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle;

/// <summary>
/// Runs the network app and the world's tick loop together and turns how they ended into the process exit code
/// (audit TS-5): a failed tick stops the app, and the host exits non-zero so its supervisor restarts it.
/// </summary>
internal static class HostLifetime
{
    /// <summary>
    /// Starts <paramref name="tickRunner"/>, runs <paramref name="runApp"/> until <paramref name="stop"/> is cancelled
    /// (Ctrl+C, or the runner after a failed tick), then stops the ticks and waits for the runner's shutdown work. An app
    /// that fails in any way ends the run the same way, so the last save runs before anything is closed.
    /// </summary>
    /// <param name="runApp">Runs the network app until the token is cancelled.</param>
    /// <param name="tickRunner">The world's tick runner, built with <c>stop.Cancel</c> as its stop callback.</param>
    /// <param name="stop">Stops both.</param>
    /// <param name="onPortTaken">Says which port is taken; called before the ticks stop.</param>
    /// <param name="logger">Says why the app failed.</param>
    /// <returns>
    /// How the ticks ended; when they ended well, <see cref="HostExitCode.PortTaken"/> or <see cref="HostExitCode.Faulted"/>
    /// for an app that could not go on.
    /// </returns>
    public static async Task<HostExitCode> RunAsync(
        Func<CancellationToken, Task> runApp, WorldTickRunner tickRunner, CancellationTokenSource stop, Action onPortTaken, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(runApp);
        ArgumentNullException.ThrowIfNull(tickRunner);
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentNullException.ThrowIfNull(onPortTaken);
        ArgumentNullException.ThrowIfNull(logger);
        HostExitCode failure = HostExitCode.Stopped;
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
            failure = HostExitCode.PortTaken;
            onPortTaken();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            failure = HostExitCode.Faulted;
            logger.LogCritical(ex, "The network app failed; the world is saved and the host ends.");
        }

        await stop.CancelAsync().ConfigureAwait(false);
        HostExitCode outcome = HostExitCodeExtensions.Of(await ticks.ConfigureAwait(false));
        return outcome == HostExitCode.Stopped ? failure : outcome;
    }
}
