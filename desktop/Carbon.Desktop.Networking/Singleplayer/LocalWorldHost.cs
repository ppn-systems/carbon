// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Singleplayer;

namespace Carbon.Desktop.Networking.Singleplayer;

/// <summary>
/// Launches and manages an unwindowed loopback-only <c>Carbon.Host</c> sidecar process for offline singleplayer (ADR-064).
/// </summary>
public sealed class LocalWorldHost : ILocalWorldHost, IDisposable
{
    private const string ReadinessPrefix = "CARBON_HOST_READY";
    private const string LocalUsername = "local";

    private static readonly TimeSpan s_startTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_gracefulStopTimeout = TimeSpan.FromSeconds(5);

    private readonly DesktopOptions _options;
    private Process? _process;

    /// <summary>Initializes a new instance of the <see cref="LocalWorldHost"/> class.</summary>
    /// <param name="options">Client options providing optional host binary path overrides.</param>
    public LocalWorldHost(DesktopOptions options) =>
        _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <inheritdoc/>
    public bool IsRunning => _process is { HasExited: false };

    /// <inheritdoc/>
    public async Task<LocalWorldEndpoint> StartAsync(LocalWorldEntry world, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        await this.StopAsync().ConfigureAwait(false);

        string hostBinary = ResolveHostBinary(_options.HostBinaryPath, AppContext.BaseDirectory)
            ?? throw new FileNotFoundException("Local server host binary could not be located.");

        (ushort tcpPort, ushort udpPort) = AllocatePortPair();
        string secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        string workingDir = ResolveWorkingDirectory(AppContext.BaseDirectory, hostBinary);

        _ = Directory.CreateDirectory(world.WorldDirectory);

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

        Process process = new() { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException("Failed to start local Carbon.Host process.");
        }

        _process = process;
        List<string> stderrTail = [];
        Task stderrTask = DrainStreamAsync(process.StandardError, stderrTail);

        try
        {
            await WaitForReadyAsync(process, tcpPort, stderrTail, cancellationToken).ConfigureAwait(false);
            _ = DrainStreamAsync(process.StandardOutput, tail: null);
            _ = stderrTask;
            return new LocalWorldEndpoint("127.0.0.1", tcpPort, udpPort, LocalUsername, secret);
        }
        catch
        {
            await this.StopAsync().ConfigureAwait(false);
            throw;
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
                process.StandardInput.Close();
            }
            catch (InvalidOperationException)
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
        if (_process is null)
        {
            return;
        }

        try
        {
            _process.StandardInput.Close();
        }
        catch (InvalidOperationException)
        {
        }

        try
        {
            if (!_process.HasExited && !_process.WaitForExit(3000))
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            _process?.Dispose();
            _process = null;
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        if (_process is null)
        {
            return ValueTask.CompletedTask;
        }

        return new ValueTask(this.StopAsync());
    }

    /// <summary>
    /// Resolves the <c>Carbon.Host</c> executable from <paramref name="configuredPath"/>, application directory,
    /// or repository build artifacts.
    /// </summary>
    public static string? ResolveHostBinary(string? configuredPath, string baseDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            string expanded = Path.GetFullPath(configuredPath.Trim());
            return File.Exists(expanded) ? expanded : null;
        }

        string exeName = OperatingSystem.IsWindows() ? "Carbon.Host.exe" : "Carbon.Host";
        string primaryConfig =
#if DEBUG
            "debug";
#else
            "release";
#endif
        string secondaryConfig =
#if DEBUG
            "release";
#else
            "debug";
#endif

        if (!string.IsNullOrWhiteSpace(baseDirectory))
        {
            string besideExe = Path.Combine(baseDirectory, exeName);
            if (File.Exists(besideExe))
            {
                return besideExe;
            }

            string nestedHost = Path.Combine(baseDirectory, "host", exeName);
            if (File.Exists(nestedHost))
            {
                return nestedHost;
            }

            DirectoryInfo? dir = new(baseDirectory);
            for (int depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
            {
                string primaryArtifact = Path.Combine(dir.FullName, "artifacts", "bin", "Carbon.Host", primaryConfig, exeName);
                if (File.Exists(primaryArtifact))
                {
                    return primaryArtifact;
                }

                string secondaryArtifact = Path.Combine(dir.FullName, "artifacts", "bin", "Carbon.Host", secondaryConfig, exeName);
                if (File.Exists(secondaryArtifact))
                {
                    return secondaryArtifact;
                }
            }
        }

        return null;
    }

    /// <summary>Allocates an ephemeral loopback <c>(tcpPort, udpPort)</c> pair where <c>udpPort = tcpPort + 1</c>.</summary>
    public static (ushort TcpPort, ushort UdpPort) AllocatePortPair()
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            using TcpListener tcp = new(IPAddress.Loopback, 0);
            tcp.Start();
            int candidate = ((IPEndPoint)tcp.LocalEndpoint).Port;
            if (candidate is <= 0 or >= 65535)
            {
                continue;
            }

            ushort tcpPort = (ushort)candidate;
            ushort udpPort = (ushort)(candidate + 1);
            try
            {
                using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, udpPort));
                tcp.Stop();
                return (tcpPort, udpPort);
            }
            catch (SocketException)
            {
                // Adjacent UDP port was busy; pick another ephemeral TCP port.
            }
        }

        throw new InvalidOperationException("Unable to allocate a loopback port pair for local host.");
    }

    private static string ResolveWorkingDirectory(string baseDirectory, string hostBinary)
    {
        string? found = FindResourcesRoot(baseDirectory) ?? FindResourcesRoot(Path.GetDirectoryName(hostBinary));
        return found ?? Path.GetDirectoryName(hostBinary) ?? baseDirectory;
    }

    private static string? FindResourcesRoot(string? startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
        {
            return null;
        }

        DirectoryInfo? dir = new(startDirectory);
        for (int i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "resources", "config")))
            {
                return dir.FullName;
            }
        }

        return null;
    }

    private static async Task WaitForReadyAsync(Process process, ushort tcpPort, List<string> stderrTail, CancellationToken cancellationToken)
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
                string detail = FormatStderrTail(stderrTail);
                throw new TimeoutException(
                    string.IsNullOrEmpty(detail)
                        ? "Timed out waiting for local Carbon.Host readiness signal."
                        : $"Timed out waiting for local Carbon.Host readiness signal: {detail}");
            }

            if (line is null)
            {
                string detail = FormatStderrTail(stderrTail);
                throw new InvalidOperationException(
                    $"Local host exited before becoming ready (code {(process.HasExited ? process.ExitCode : -1)}): {detail}");
            }

            if (line.StartsWith(ReadinessPrefix, StringComparison.Ordinal))
            {
                await WaitForTcpListenerAsync(process, tcpPort, timeoutCts.Token, cancellationToken).ConfigureAwait(false);
                return;
            }
        }

        string timeoutDetail = FormatStderrTail(stderrTail);
        throw new TimeoutException(
            string.IsNullOrEmpty(timeoutDetail)
                ? "Timed out waiting for local Carbon.Host readiness signal."
                : $"Timed out waiting for local Carbon.Host readiness signal: {timeoutDetail}");
    }

    private static async Task WaitForTcpListenerAsync(
        Process process,
        ushort tcpPort,
        CancellationToken timeoutToken,
        CancellationToken callerToken)
    {
        long deadline = Environment.TickCount64 + 2000L;
        while (Environment.TickCount64 < deadline && !process.HasExited)
        {
            try
            {
                if (IsTcpPortListening(tcpPort))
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
    }

    private static bool IsTcpPortListening(ushort port)
    {
        IPEndPoint[] endpoints = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        for (int i = 0; i < endpoints.Length; i++)
        {
            if (endpoints[i].Port == port)
            {
                return true;
            }
        }

        return false;
    }

    private static string FormatStderrTail(List<string> tail)
    {
        lock (tail)
        {
            return tail.Count == 0 ? string.Empty : string.Join(Environment.NewLine, tail);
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

                lock (tail)
                {
                    if (tail.Count >= 16)
                    {
                        tail.RemoveAt(0);
                    }

                    tail.Add(line);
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
