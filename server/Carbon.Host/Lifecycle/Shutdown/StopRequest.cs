// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Application.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle.Shutdown;

/// <summary>
/// The one request to stop the host, and the SIGTERM registration that raises it. Registered before the stores are opened
/// and disposed after they are closed: a second SIGTERM while they close must not end the process.
/// </summary>
internal sealed class StopRequest : IDisposable
{
    private readonly CancellationTokenSource _source = new();
    private readonly IDisposable _termination;
    private StopCountdown? _countdown;

    /// <summary>Registers for SIGTERM.</summary>
    /// <param name="logger">Says that the signal arrived.</param>
    /// <param name="noticeSeconds">How long players are warned, once there is a countdown.</param>
    public StopRequest(ILogger logger, int noticeSeconds) =>
        // Until the countdown exists, and after its one notice, the signal cancels the stop, which the run then finds.
        _termination = TerminationSignal.Register(_source, logger, () => _countdown?.TryTerminate(noticeSeconds) == true);

    /// <summary>Gets what every part of the run stops on.</summary>
    public CancellationToken Token => _source.Token;

    /// <summary>Gets the source, for the parts that raise a stop themselves.</summary>
    public CancellationTokenSource Source => _source;

    /// <summary>Lets SIGTERM warn the players through <paramref name="countdown"/> before it stops the host.</summary>
    public void WarnThrough(StopCountdown countdown) => _countdown = countdown;

    /// <summary>Makes Ctrl+C the same orderly stop.</summary>
    public void WatchConsole() =>
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _source.Cancel();
        };

    /// <inheritdoc/>
    public void Dispose()
    {
        _termination.Dispose();
        _source.Dispose();
    }
}
