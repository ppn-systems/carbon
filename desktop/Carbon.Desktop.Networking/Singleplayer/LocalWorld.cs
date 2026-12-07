// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Launches and manages an unwindowed loopback-only <c>Carbon.Host</c> sidecar process for offline singleplayer (ADR-064).
/// </summary>
public sealed class LocalWorld : ILocalWorld, IDisposable
{
    private const string ReadinessPrefix = "CARBON_HOST_READY";
    private const string LocalUsername = "local";
    private const int MaxStartAttempts = 2;
    private const int DiagnosticTailCapacity = 16;
    private const long TcpListenerWaitMs = 8000L;

    private static readonly TimeSpan s_startTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_gracefulStopTimeout = TimeSpan.FromSeconds(5);

    private readonly DesktopOptions _options;
    private readonly Lock _stdinLock = new();
    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "_process is atomically exchanged and disposed in StopAsync and Dispose.")]
    private Process? _process;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="LocalWorld"/> class.</summary>
    /// <param name="options">Client options providing optional host binary path overrides.</param>
    public LocalWorld(DesktopOptions options) =>
        _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <inheritdoc/>
    public bool IsRunning
    {
        get
        {
            Process? process = Volatile.Read(ref _process);
            if (process is null || Volatile.Read(ref _disposed) != 0)
            {
                return false;
            }

            try
            {
                return !process.HasExited;
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
            {
                return false;
            }
        }
    }

    /// <inheritdoc/>
    public async Task<LocalWorldEndpoint> StartAsync(LocalWorldEntry world, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        await this.StopAsync().ConfigureAwait(false);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        string hostBinary = ResolveHostBinary(_options.HostBinaryPath, AppContext.BaseDirectory)
            ?? throw new FileNotFoundException("Local server host binary could not be located.");

        if (!OperatingSystem.IsWindows())
        {
            EnsureUnixExecutePermission(hostBinary);
        }

        string workingDir = LocalHostLocator.ResolveWorkingDirectory(AppContext.BaseDirectory, hostBinary);
        _ = Directory.CreateDirectory(world.WorldDirectory);

        for (int attempt = 1; attempt <= MaxStartAttempts; attempt++)
        {
            (ushort tcpPort, ushort udpPort) = AllocatePortPair();
            string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

            ProcessStartInfo startInfo = new()
            {
                FileName = hostBinary,
                WorkingDirectory = workingDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };

            startInfo.ArgumentList.Add("--singleplayer");
            startInfo.ArgumentList.Add("--parent-pid");
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

            startInfo.Environment["CARBON_SINGLEPLAYER"] = "1";
            startInfo.Environment["CARBON_SINGLEPLAYER_SECRET"] = secret;
            startInfo.Environment["CARBON_PARENT_PID"] = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
            startInfo.Environment["CARBON_DB_PROVIDER"] = "sqlite";
            startInfo.Environment["CARBON_DB_CONNECTION"] = string.Join(' ', "data", $"source={world.DatabasePath}");
            startInfo.Environment["CARBON_WORLD_SEED"] = world.Seed.ToString(CultureInfo.InvariantCulture);
            startInfo.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(CultureInfo.InvariantCulture);
            startInfo.Environment["CARBON_UDP_PORT"] = udpPort.ToString(CultureInfo.InvariantCulture);
            startInfo.Environment["CARBON_WS_PORT"] = "0";
            startInfo.Environment["CARBON_CONFIG_HOT_RELOAD"] = "0";
            if (world.AllowCheats)
            {
                startInfo.Environment["CARBON_SINGLEPLAYER_ALLOW_CHEATS"] = "1";
            }
            else
            {
                _ = startInfo.Environment.Remove("CARBON_SINGLEPLAYER_ALLOW_CHEATS");
            }

            Process process = new() { StartInfo = startInfo, EnableRaisingEvents = true };
            if (!process.Start())
            {
                process.Dispose();
                throw new InvalidOperationException("Failed to start local Carbon.Host process.");
            }

            Process? previous = Interlocked.Exchange(ref _process, process);
            previous?.Dispose();
            if (Volatile.Read(ref _disposed) != 0)
            {
                await this.StopAsync().ConfigureAwait(false);
                throw new ObjectDisposedException(nameof(LocalWorld));
            }

            List<string> stderrTail = [];
            List<string> stdoutTail = [];
            Task stderrTask = DrainStreamAsync(process.StandardError, stderrTail);

            try
            {
                await WaitForReadyAsync(process, tcpPort, stdoutTail, stderrTail, cancellationToken).ConfigureAwait(false);
                _ = DrainStreamAsync(process.StandardOutput, tail: null);
                _ = stderrTask;
                return new LocalWorldEndpoint("127.0.0.1", tcpPort, udpPort, LocalUsername, secret);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                await this.StopAsync().ConfigureAwait(false);
                throw;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                await this.StopAsync().ConfigureAwait(false);
                TryWriteLaunchLog(world.WorldDirectory, attempt, hostBinary, workingDir, tcpPort, udpPort, ex, stdoutTail, stderrTail);

                if (attempt < MaxStartAttempts &&
                    !cancellationToken.IsCancellationRequested &&
                    Volatile.Read(ref _disposed) == 0 &&
                    ex is InvalidOperationException)
                {
                    continue;
                }

                throw;
            }
        }

        throw new InvalidOperationException("Failed to start local Carbon.Host process.");
    }

    /// <inheritdoc/>
    public bool TrySetCheatsEnabled(bool enabled)
    {
        Process? process = Volatile.Read(ref _process);
        if (process is null || Volatile.Read(ref _disposed) != 0)
        {
            return false;
        }

        try
        {
            lock (_stdinLock)
            {
                if (Volatile.Read(ref _disposed) != 0 || process.HasExited)
                {
                    return false;
                }

                process.StandardInput.WriteLine(Carbon.Contracts.Common.SidecarControlCommand.FormatCheats(enabled));
                process.StandardInput.Flush();
                return true;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ObjectDisposedException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task StopAsync()
    {
        Process? process = Interlocked.Exchange(ref _process, null);
        if (process is null)
        {
            return;
        }

        try
        {
            try
            {
                // Closing stdin triggers ParentProcessWatchdog inside Carbon.Host so SQLite flushes cleanly.
                lock (_stdinLock)
                {
                    process.StandardInput.Close();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ObjectDisposedException)
            {
            }

            if (!process.HasExited)
            {
                using CancellationTokenSource waitCts = new(s_gracefulStopTimeout);
                try
                {
                    await process.WaitForExitAsync(waitCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }

            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                using CancellationTokenSource killWaitCts = new(TimeSpan.FromSeconds(2));
                try
                {
                    await process.WaitForExitAsync(killWaitCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
            }
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _ = Interlocked.Exchange(ref _disposed, 1);
        Process? process = Interlocked.Exchange(ref _process, null);
        if (process is null)
        {
            return;
        }

        try
        {
            try
            {
                lock (_stdinLock)
                {
                    process.StandardInput.Close();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or ObjectDisposedException)
            {
            }

            if (!process.HasExited && !process.WaitForExit(3000))
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(1000);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ObjectDisposedException)
        {
        }
        finally
        {
            process.Dispose();
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _ = Interlocked.Exchange(ref _disposed, 1);
        if (Volatile.Read(ref _process) is null)
        {
            return ValueTask.CompletedTask;
        }

        return new ValueTask(this.StopAsync());
    }

    /// <summary>
    /// Resolves the <c>Carbon.Host</c> executable from <paramref name="configuredPath"/>, application directory,
    /// or repository build artifacts.
    /// </summary>
    public static string? ResolveHostBinary(string? configuredPath, string baseDirectory) =>
        LocalHostLocator.ResolveHostBinary(configuredPath, baseDirectory);

    /// <summary>Allocates an ephemeral loopback <c>(tcpPort, udpPort)</c> pair where <c>udpPort = tcpPort + 1</c>.</summary>
    public static (ushort TcpPort, ushort UdpPort) AllocatePortPair() =>
        LoopbackPortAllocator.AllocatePortPair();

    [UnsupportedOSPlatform("windows")]
    private static void EnsureUnixExecutePermission(string path)
    {
        try
        {
            UnixFileMode mode = File.GetUnixFileMode(path);
            if ((mode & UnixFileMode.UserExecute) == 0)
            {
                File.SetUnixFileMode(path, mode | UnixFileMode.UserExecute);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Fall through so Process.Start reports any real execution failure.
        }
    }

    private static async Task WaitForReadyAsync(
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
                string detail = FormatFailureDetail(stderrTail, stdoutTail);
                throw new InvalidOperationException(
                    $"Local host exited before becoming ready (code {(process.HasExited ? process.ExitCode : -1)}): {detail}");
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

    private static string FormatStderrTail(List<string> tail)
    {
        lock (tail)
        {
            return tail.Count == 0 ? string.Empty : string.Join(Environment.NewLine, tail);
        }
    }

    private static string FormatFailureDetail(List<string> stderrTail, List<string> stdoutTail)
    {
        string stderrText = FormatStderrTail(stderrTail);
        string stdoutText = FormatStderrTail(stdoutTail);
        if (stderrText.Length > 0 && stdoutText.Length > 0)
        {
            return $"{stderrText}{Environment.NewLine}[stdout]{Environment.NewLine}{stdoutText}";
        }

        return stderrText.Length > 0 ? stderrText : stdoutText;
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

    private static void TryWriteLaunchLog(
        string worldDirectory,
        int attempt,
        string hostBinary,
        string workingDirectory,
        ushort tcpPort,
        ushort udpPort,
        Exception ex,
        List<string> stdoutTail,
        List<string> stderrTail)
    {
        try
        {
            string detail = FormatFailureDetail(stderrTail, stdoutTail);
            File.AppendAllText(
                Path.Combine(worldDirectory, "host-launch.log"),
                $"[{DateTimeOffset.UtcNow:O}] attempt={attempt} binary=\"{hostBinary}\" cwd=\"{workingDirectory}\" ports={tcpPort}/{udpPort} error=\"{ex.GetType().Name}: {ex.Message}\"{Environment.NewLine}" +
                (string.IsNullOrEmpty(detail) ? string.Empty : detail + Environment.NewLine));
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static async Task DrainStreamAsync(StreamReader reader, List<string>? tail)
    {
        try
        {
            while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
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
}
