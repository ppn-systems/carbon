// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Networking.Singleplayer;

namespace Carbon.Desktop.LocalWorlds;

/// <summary>
/// Waits for the local <c>Carbon.Host</c> sidecar's <c>CARBON_HOST_READY</c> stdout signal and loopback TCP listener,
/// while buffering bounded stdout/stderr tails for startup failure diagnostics (SRP / ADR-064).
/// </summary>
internal static class LocalServerReadiness
{
    /// <summary><c>Carbon.Host</c>'s exit code when another host has the world open.</summary>
    internal const int WorldAlreadyOpenExitCode = 3;

    /// <summary><c>Carbon.Host</c>'s exit code when the world's database is of another version.</summary>
    internal const int WorldOutdatedExitCode = 4;

    private const string ReadinessPrefix = "CARBON_HOST_READY";
    private const int DiagnosticTailCapacity = 16;
    private const long TcpListenerWaitMs = 8000L;
    private static readonly TimeSpan s_startTimeout = TimeSpan.FromSeconds(15);

    internal static async Task WaitForReadyAsync(
        Process process,
        ushort tcpPort,
        List<string> stdoutTail,
        List<string> stderrTail,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(s_startTimeout);

        while (!timeoutCts.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await process.StandardOutput.ReadLineAsync(timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
            {
                string detail = FormatFailureDetail(stderrTail, stdoutTail);
                throw new TimeoutException(
                    string.IsNullOrEmpty(detail)
                        ? "Timed out waiting for local Carbon.Host readiness signal."
                        : $"Timed out waiting for local Carbon.Host readiness signal: {detail}");
            }

            if (line is null)
            {
                // Stdout closes a moment before the exit code can be read.
                await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
                if (process.ExitCode == WorldAlreadyOpenExitCode)
                {
                    throw new LocalWorldInUseException();
                }

                if (process.ExitCode == WorldOutdatedExitCode)
                {
                    throw new LocalWorldOutdatedException();
                }

                string detail = FormatFailureDetail(stderrTail, stdoutTail);
                throw new InvalidOperationException(
                    $"Local host exited before becoming ready (code {process.ExitCode}): {detail}");
            }

            if (line.StartsWith(ReadinessPrefix, StringComparison.Ordinal))
            {
                await WaitForTcpListenerAsync(process, tcpPort, stdoutTail, stderrTail, timeoutCts.Token, cancellationToken).ConfigureAwait(false);
                return;
            }

            AppendTailLine(stdoutTail, line);
        }

        string timeoutDetail = FormatFailureDetail(stderrTail, stdoutTail);
        throw new TimeoutException(
            string.IsNullOrEmpty(timeoutDetail)
                ? "Timed out waiting for local Carbon.Host readiness signal."
                : $"Timed out waiting for local Carbon.Host readiness signal: {timeoutDetail}");
    }

    internal static async Task DrainStreamAsync(StreamReader reader, List<string>? tail, Action<string>? onLine = null)
    {
        try
        {
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                onLine?.Invoke(line);
                if (tail is null)
                {
                    continue;
                }

                AppendTailLine(tail, line);
            }
        }
        catch (IOException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    internal static string FormatFailureDetail(List<string> stderrTail, List<string> stdoutTail)
    {
        string stderrText = FormatTail(stderrTail);
        string stdoutText = FormatTail(stdoutTail);
        if (stderrText.Length > 0 && stdoutText.Length > 0)
        {
            return $"{stderrText}{Environment.NewLine}[stdout]{Environment.NewLine}{stdoutText}";
        }

        return stderrText.Length > 0 ? stderrText : stdoutText;
    }

    private static async Task WaitForTcpListenerAsync(
        Process process,
        ushort tcpPort,
        List<string> stdoutTail,
        List<string> stderrTail,
        CancellationToken timeoutToken,
        CancellationToken callerToken)
    {
        long deadline = Environment.TickCount64 + TcpListenerWaitMs;
        while (Environment.TickCount64 < deadline && !process.HasExited)
        {
            try
            {
                if (LoopbackPortAllocator.IsTcpPortListening(tcpPort))
                {
                    return;
                }
            }
            catch (NetworkInformationException)
            {
                try
                {
                    await Task.Delay(50, timeoutToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!callerToken.IsCancellationRequested && timeoutToken.IsCancellationRequested)
                {
                    throw new TimeoutException("Timed out waiting for local Carbon.Host TCP listener.");
                }

                return;
            }

            try
            {
                await Task.Delay(25, timeoutToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!callerToken.IsCancellationRequested && timeoutToken.IsCancellationRequested)
            {
                throw new TimeoutException("Timed out waiting for local Carbon.Host TCP listener.");
            }
        }

        if (process.HasExited)
        {
            string detail = FormatFailureDetail(stderrTail, stdoutTail);
            throw new InvalidOperationException(
                string.IsNullOrEmpty(detail)
                    ? $"Local Carbon.Host exited before opening TCP port {tcpPort} (code {process.ExitCode})."
                    : $"Local Carbon.Host exited before opening TCP port {tcpPort} (code {process.ExitCode}): {detail}");
        }

        if (!LoopbackPortAllocator.IsTcpPortListening(tcpPort))
        {
            throw new TimeoutException($"Timed out waiting for local Carbon.Host TCP listener on port {tcpPort}.");
        }
    }

    private static string FormatTail(List<string> tail)
    {
        lock (tail)
        {
            return tail.Count == 0 ? string.Empty : string.Join(Environment.NewLine, tail);
        }
    }

    private static void AppendTailLine(List<string> tail, string line)
    {
        lock (tail)
        {
            if (tail.Count >= DiagnosticTailCapacity)
            {
                tail.RemoveAt(0);
            }

            tail.Add(line);
        }
    }
}
