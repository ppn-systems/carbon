// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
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
    private const string LocalUsername = "local";
    private const int MaxStartAttempts = 2;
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

        (string hostBinary, string workingDir) = LocalHostLaunchOptions.PrepareBinary(_options.HostBinaryPath);
        _ = Directory.CreateDirectory(world.WorldDirectory);

        for (int attempt = 1; attempt <= MaxStartAttempts; attempt++)
        {
            (ProcessStartInfo startInfo, ushort tcpPort, ushort udpPort, string secret) =
                LocalHostLaunchOptions.CreateStartInfo(hostBinary, workingDir, world, _options.ResolveEffectiveModsDirectory());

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
            Task stderrTask = LocalHostReadinessProbe.DrainStreamAsync(process.StandardError, stderrTail);

            try
            {
                await LocalHostReadinessProbe.WaitForReadyAsync(process, tcpPort, stdoutTail, stderrTail, cancellationToken).ConfigureAwait(false);
                _ = LocalHostReadinessProbe.DrainStreamAsync(process.StandardOutput, tail: null);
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
                LocalHostLaunchOptions.TryWriteLaunchLog(world.WorldDirectory, attempt, hostBinary, workingDir, tcpPort, udpPort, ex, stdoutTail, stderrTail);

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
    public bool TrySetCheatsEnabled(bool enabled) =>
        this.TrySendControlLine(Carbon.Contracts.Common.SidecarControlCommand.FormatCheats(enabled));

    /// <inheritdoc/>
    public bool TrySetGameMode(Carbon.Contracts.Common.GameMode mode) =>
        this.TrySendControlLine(Carbon.Contracts.Common.SidecarControlCommand.FormatGameMode(mode));

    private bool TrySendControlLine(string line)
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

                process.StandardInput.WriteLine(line);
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
            this.CloseStdinQuietly(process);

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
            this.CloseStdinQuietly(process);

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
    internal static string? ResolveHostBinary(string? configuredPath, string baseDirectory) =>
        LocalHostLocator.ResolveHostBinary(configuredPath, baseDirectory);

    /// <summary>Allocates an ephemeral loopback <c>(tcpPort, udpPort)</c> pair where <c>udpPort = tcpPort + 1</c>.</summary>
    internal static (ushort TcpPort, ushort UdpPort) AllocatePortPair() =>
        LoopbackPortAllocator.AllocatePortPair();

    private void CloseStdinQuietly(Process process)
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
    }
}
