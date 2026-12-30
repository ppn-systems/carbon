// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle.Shutdown;

/// <summary>
/// Monitors parent client liveness (<c>--parent-pid</c> and redirected <c>stdin</c> EOF) in sidecar mode (ADR-064),
/// cancelling the server shutdown token when the parent desktop client exits or crashes so SQLite flushes cleanly
/// without leaving orphan <c>Carbon.Host</c> processes behind.
/// </summary>
internal sealed class ParentProcessWatchdog : IDisposable
{
    private readonly CancellationTokenSource _monitorCts = new();
    private readonly Task? _parentTask;
    private readonly Thread? _stdinThread;
    private readonly Action? _beforeStop;
    private int _disposed;

    /// <summary>Initializes a new watchdog monitoring <paramref name="parentPid"/> and/or <c>stdin</c> EOF.</summary>
    public ParentProcessWatchdog(
        int? parentPid,
        bool watchStdinEof,
        CancellationTokenSource shutdownCts,
        Action<string>? onControlLine = null,
        ILogger? logger = null,
        Action? beforeStop = null)
        : this(
            parentPid,
            watchStdinEof && Console.IsInputRedirected ? Console.In : null,
            isProcessAlive: null,
            shutdownCts,
            onControlLine,
            logger,
            beforeStop)
    {
    }

    /// <summary>Testable overload accepting custom parent liveness and <c>stdin</c> readers.</summary>
    internal ParentProcessWatchdog(
        int? parentPid,
        TextReader? stdinReader,
        Func<int, bool>? isProcessAlive,
        CancellationTokenSource shutdownCts,
        Action<string>? onControlLine = null,
        ILogger? logger = null,
        Action? beforeStop = null)
    {
        ArgumentNullException.ThrowIfNull(shutdownCts);
        _beforeStop = beforeStop;

        if (parentPid is > 0)
        {
            _parentTask = isProcessAlive is null
                ? this.WaitForParentExitAsync(parentPid.Value, shutdownCts, _monitorCts.Token)
                : this.WatchParentPollingAsync(parentPid.Value, isProcessAlive, shutdownCts, _monitorCts.Token);
        }

        if (stdinReader is not null)
        {
            // Console.In uses SyncTextReader, whose ReadLineAsync blocks synchronously on the caller's thread
            // until a line or EOF arrives; pump it on a dedicated background thread so Program.Main never stalls.
            _stdinThread = new Thread(() => this.WatchStdinBlocking(stdinReader, shutdownCts, _monitorCts.Token, onControlLine, logger))
            {
                IsBackground = true,
                Name = "Carbon.ParentStdinWatchdog",
            };
            _stdinThread.Start();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _monitorCts.Cancel();
        try
        {
            _ = _parentTask?.Wait(TimeSpan.FromMilliseconds(250));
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

    private async Task WaitForParentExitAsync(
        int parentPid,
        CancellationTokenSource shutdownCts,
        CancellationToken monitorToken)
    {
        try
        {
            using Process parent = Process.GetProcessById(parentPid);
            if (!parent.HasExited)
            {
                await parent.WaitForExitAsync(monitorToken).ConfigureAwait(false);
            }

            await this.StopHostAsync(shutdownCts).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            await this.StopHostAsync(shutdownCts).ConfigureAwait(false);
        }
    }

    private async Task WatchParentPollingAsync(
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
                    await this.StopHostAsync(shutdownCts).ConfigureAwait(false);
                    return;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(500), monitorToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void SayFarewell()
    {
        try
        {
            _beforeStop?.Invoke();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The host stops whether or not anybody could be told.
        }
    }

    private async Task StopHostAsync(CancellationTokenSource shutdownCts)
    {
        this.SayFarewell();
        try
        {
            await shutdownCts.CancelAsync().ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void WatchStdinBlocking(
        TextReader stdinReader,
        CancellationTokenSource shutdownCts,
        CancellationToken monitorToken,
        Action<string>? onControlLine,
        ILogger? logger)
    {
        try
        {
            while (!monitorToken.IsCancellationRequested && !shutdownCts.IsCancellationRequested)
            {
                string? line = stdinReader.ReadLine();
                if (line is null)
                {
                    this.SayFarewell();
                    try
                    {
                        shutdownCts.Cancel();
                    }
                    catch (ObjectDisposedException)
                    {
                    }

                    return;
                }

                if (onControlLine is not null)
                {
                    try
                    {
                        onControlLine(line);
                    }
                    catch (Exception ex) when (ex is not OutOfMemoryException)
                    {
                        if (logger is not null && logger.IsEnabled(LogLevel.Warning))
                        {
                            logger.LogWarning(ex, "Unhandled error processing sidecar control line.");
                        }
                    }
                }
            }
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
