// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Turns SIGTERM (<c>docker stop</c>, a supervisor restart) into the same orderly shutdown as Ctrl+C.
/// </summary>
internal static class TerminationSignal
{
    /// <summary>
    /// Cancels <paramref name="stop"/> on every SIGTERM and keeps the runtime from ending the process, which then exits
    /// when <c>Main</c> returns, after the final flush. Register before the stores are opened and dispose after they are
    /// closed: once the registration is disposed, the next SIGTERM ends the process at once.
    /// <paramref name="beginNotice"/> may answer that it will cancel <paramref name="stop"/> itself, after warning the
    /// players.
    /// </summary>
    public static IDisposable Register(CancellationTokenSource stop, ILogger logger, Func<bool>? beginNotice = null)
    {
        ArgumentNullException.ThrowIfNull(stop);
        ArgumentNullException.ThrowIfNull(logger);
        return PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            // Before anything that can throw: without it the runtime ends the process when this handler returns.
            context.Cancel = true;
            logger.LogInformation("Received SIGTERM; saving the world and shutting down.");
            if (beginNotice?.Invoke() != true)
            {
                stop.Cancel();
            }
        });
    }
}
