// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Monitors parent client liveness (<c>--parent-pid</c> and redirected <c>stdin</c> EOF) in sidecar mode (ADR-064),
/// cancelling the server shutdown token when the parent desktop client exits or crashes so SQLite flushes cleanly
/// without leaving orphan <c>Carbon.Host</c> processes behind.
/// </summary>
internal sealed class ParentProcessWatchdog : IDisposable
{
    private readonly CancellationTokenSource _monitorCts = new();
    private readonly Task? _parentTask;
    private readonly Task? _stdinTask;

    /// <summary>Initializes a new watchdog monitoring <paramref name="parentPid"/> and/or <c>stdin</c> EOF.</summary>
    public ParentProcessWatchdog(int? parentPid, bool watchStdinEof, CancellationTokenSource shutdownCts)
        : this(
            parentPid,
            watchStdinEof && Console.IsInputRedirected ? Console.In : null,
            isProcessAlive: null,
            shutdownCts)
    {
    }

    /// <summary>Testable overload accepting custom parent liveness and <c>stdin</c> readers.</summary>
    internal ParentProcessWatchdog(
        int? parentPid,
        TextReader? stdinReader,
        Func<int, bool>? isProcessAlive,
        CancellationTokenSource shutdownCts)
    {
        ArgumentNullException.ThrowIfNull(shutdownCts);

        if (parentPid is > 0)
        {
            _parentTask = WatchParentAsync(parentPid.Value, isProcessAlive ?? DefaultIsProcessAlive, shutdownCts, _monitorCts.Token);
        }

        if (stdinReader is not null)
        {
            _stdinTask = WatchStdinAsync(stdinReader, shutdownCts, _monitorCts.Token);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _monitorCts.Cancel();
        try
        {
            _ = _parentTask?.Wait(TimeSpan.FromMilliseconds(250));
            _ = _stdinTask?.Wait(TimeSpan.FromMilliseconds(250));
        }
        catch (AggregateException)
        {
            // Cancellation / teardown races are expected during host shutdown.
        }
        catch (OperationCanceledException)
        {
        }

        _monitorCts.Dispose();
    }

    private static async Task WatchParentAsync(
        int parentPid,
        Func<int, bool> isProcessAlive,
        CancellationTokenSource shutdownCts,
        CancellationToken monitorToken)
    {
        try
        {
            while (!monitorToken.IsCancellationRequested && !shutdownCts.IsCancellationRequested)
            {
                if (!isProcessAlive(parentPid))
                {
                    await shutdownCts.CancelAsync().ConfigureAwait(false);
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(500), monitorToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task WatchStdinAsync(
        TextReader stdinReader,
        CancellationTokenSource shutdownCts,
        CancellationToken monitorToken)
    {
        try
        {
            while (!monitorToken.IsCancellationRequested && !shutdownCts.IsCancellationRequested)
            {
                string? line = await stdinReader.ReadLineAsync(monitorToken).ConfigureAwait(false);
                if (line is null)
                {
                    await shutdownCts.CancelAsync().ConfigureAwait(false);
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static bool DefaultIsProcessAlive(int pid)
    {
        try
        {
            using Process parent = Process.GetProcessById(pid);
            return !parent.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
