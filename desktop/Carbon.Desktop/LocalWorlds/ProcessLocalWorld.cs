// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Singleplayer;
using Carbon.App.Abstractions.Singleplayer.Lan;
using Carbon.App.Abstractions.Singleplayer.Storage;
using Carbon.App.Networking.Singleplayer;

namespace Carbon.Desktop.LocalWorlds;

/// <summary>
/// Launches and manages an unwindowed loopback-only <c>Carbon.Host</c> sidecar process for offline singleplayer (ADR-064).
/// </summary>
internal sealed class ProcessLocalWorld : ILocalWorld, IDisposable
{
    private const string LocalUsername = "local";
    private const int MaxStartAttempts = 2;

    /// <summary>The port a local world takes when it is free, so that a guest's saved connection still works (ADR-203 D6).</summary>
    internal const ushort PreferredPort = 57210;

    /// <summary>
    /// How long a stop of the host may take without a notice: the last save, friends and guilds, builds and a backup that
    /// still runs (ADR-175 D3). A test compares it with the host's.
    /// </summary>
    internal static readonly TimeSpan HostStopBudget = TimeSpan.FromSeconds(40);

    private readonly PathOptions _options;
    private readonly LocalWorldBackup _backup;
    private readonly LanDoorView _door = new(LanAddressBook.Read);
    private readonly Lock _stdinLock = new();
    [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "_run's process is atomically exchanged and disposed in StopAsync and Dispose.")]
    private LocalServerRun? _run;
    private int _disposed;

    /// <summary>Initializes a new instance of the <see cref="ProcessLocalWorld"/> class.</summary>
    /// <param name="options">Where the host binary and the mods are.</param>
    public ProcessLocalWorld(PathOptions options)
        : this(options, TimeProvider.System)
    {
    }

    internal ProcessLocalWorld(PathOptions options, TimeProvider time)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _backup = new LocalWorldBackup(time);
        this.Land = new LocalServerLandSettings(options);
    }

    /// <inheritdoc/>
    public ILandSettings Land { get; }

    /// <summary>Gets how long a stopping host is waited for before it is killed.</summary>
    internal TimeSpan StopTimeout { get; init; } = HostStopBudget + TimeSpan.FromSeconds(5);

    /// <inheritdoc/>
    public bool IsRunning
    {
        get
        {
            Process? process = Volatile.Read(ref _run)?.Process;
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
        _ = await this.StopAsync().ConfigureAwait(false);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        (string hostBinary, string workingDir) = LocalServerLaunch.PrepareBinary(_options.HostBinaryPath);
        _ = Directory.CreateDirectory(world.WorldDirectory);

        for (int attempt = 1; attempt <= MaxStartAttempts; attempt++)
        {
            (ProcessStartInfo startInfo, ushort tcpPort, ushort udpPort, string secret) =
                LocalServerLaunch.CreateStartInfo(hostBinary, workingDir, world, _options.ResolveEffectiveModsDirectory());

            Process process = new() { StartInfo = startInfo, EnableRaisingEvents = true };
            if (!process.Start())
            {
                process.Dispose();
                throw new InvalidOperationException("Failed to start local Carbon.Host process.");
            }

            LocalServerRun run = this.Adopt(process, world.WorldDirectory);
            if (Volatile.Read(ref _disposed) != 0)
            {
                _ = await this.StopAsync().ConfigureAwait(false);
                throw new ObjectDisposedException(nameof(ProcessLocalWorld));
            }

            List<string> stderrTail = run.StderrTail;
            List<string> stdoutTail = run.StdoutTail;
            run.ErrorDrain = LocalServerReadiness.DrainStreamAsync(process.StandardError, stderrTail);

            try
            {
                await LocalServerReadiness.WaitForReadyAsync(process, tcpPort, stdoutTail, stderrTail, cancellationToken).ConfigureAwait(false);
                this.Listen(run, tcpPort);
                run.BackupWorld = world;
                return new LocalWorldEndpoint("127.0.0.1", tcpPort, udpPort, LocalUsername, secret);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _ = await this.StopAsync().ConfigureAwait(false);
                throw;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = await this.StopAsync().ConfigureAwait(false);
                LocalServerLaunch.TryWriteLaunchLog(world.WorldDirectory, attempt, hostBinary, workingDir, tcpPort, udpPort, ex, stdoutTail, stderrTail);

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

    /// <summary>Takes over a started host: it is the one that stopping and disposing end (tests hand in a script).</summary>
    internal LocalServerRun Adopt(Process process, string worldDirectory)
    {
        LocalServerRun run = new(worldDirectory) { Process = process };
        Interlocked.Exchange(ref _run, run)?.Process.Dispose();
        return run;
    }

    /// <summary>Reads what a ready host writes from here on, the state of its door among it.</summary>
    internal void Listen(LocalServerRun run, ushort tcpPort)
    {
        _door.Reset(tcpPort);
        run.OutputDrain = LocalServerReadiness.DrainStreamAsync(run.Process.StandardOutput, run.StdoutTail, _door.Read);
    }

    /// <summary>Takes over a started host with its world entry so a clean stop also writes an automatic backup.</summary>
    internal LocalServerRun Adopt(Process process, LocalWorldEntry world)
    {
        LocalServerRun run = this.Adopt(process, world.WorldDirectory);
        run.BackupWorld = world;
        return run;
    }

    /// <inheritdoc/>
    public bool TrySetCheatsEnabled(bool enabled) =>
        this.TrySendControlLine(Carbon.Contracts.Common.Sidecar.SidecarControlCommand.FormatCheats(enabled));

    /// <inheritdoc/>
    public bool TrySetGameMode(Carbon.Contracts.Common.Sidecar.GameMode mode) =>
        this.TrySendControlLine(Carbon.Contracts.Common.Sidecar.SidecarControlCommand.FormatGameMode(mode));

    /// <inheritdoc/>
    public bool TrySetPaused(bool paused) =>
        this.TrySendControlLine(Carbon.Contracts.Common.Sidecar.SidecarControlCommand.FormatPause(paused));

    /// <inheritdoc/>
    public LanStatus Lan => _door.Status;

    /// <inheritdoc/>
    public bool TrySetLanOpen(bool open)
    {
        // Said before the line is sent: the answer may be read before the call returns.
        LanStatus before = _door.Status;
        _door.Asked(open);
        if (this.TrySendControlLine(Carbon.Contracts.Common.Sidecar.SidecarControlCommand.FormatLan(open)))
        {
            return true;
        }

        _door.Restore(before);
        return false;
    }

    /// <inheritdoc/>
    public bool TrySendOut(string guest) =>
        this.TrySendControlLine(Carbon.Contracts.Common.Sidecar.SidecarControlCommand.FormatSendOut(guest));

    private bool TrySendControlLine(string line)
    {
        Process? process = Volatile.Read(ref _run)?.Process;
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
    public async Task<LocalWorldStop> StopAsync()
    {
        LocalServerRun? run = Interlocked.Exchange(ref _run, null);
        if (run is null)
        {
            return default;
        }

        LocalWorldStop stop;
        try
        {
            this.CloseStdinQuietly(run.Process);
            stop = await LocalServerShutdown.FinishAsync(run, this.StopTimeout).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            stop = new LocalWorldStop(LocalWorldSave.NotSaved, null);
        }
        finally
        {
            run.Process.Dispose();
            _door.Reset(0);
        }

        if (stop.Save == LocalWorldSave.Saved && run.BackupWorld is { } world)
        {
            this.TryWriteAutomaticBackup(world);
        }

        return stop;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _ = Interlocked.Exchange(ref _disposed, 1);
        LocalServerRun? run = Interlocked.Exchange(ref _run, null);
        if (run is null)
        {
            return;
        }

        LocalWorldStop stop;
        try
        {
            this.CloseStdinQuietly(run.Process);
            stop = LocalServerShutdown.Finish(run, this.StopTimeout);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or ObjectDisposedException)
        {
            stop = new LocalWorldStop(LocalWorldSave.NotSaved, null);
        }
        finally
        {
            run.Process.Dispose();
        }

        if (stop.Save == LocalWorldSave.Saved && run.BackupWorld is { } world)
        {
            this.TryWriteAutomaticBackup(world);
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _ = Interlocked.Exchange(ref _disposed, 1);
        if (Volatile.Read(ref _run) is null)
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
        LocalServerLocator.ResolveHostBinary(configuredPath, baseDirectory);

    /// <summary>Allocates an ephemeral loopback <c>(tcpPort, udpPort)</c> pair where <c>udpPort = tcpPort + 1</c>.</summary>
    internal static (ushort TcpPort, ushort UdpPort) AllocatePortPair() =>
        LoopbackPortAllocator.AllocatePortPair();

    private void TryWriteAutomaticBackup(LocalWorldEntry world)
    {
        try
        {
            _ = _backup.Write(world, automatic: true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"[Worlds] Could not back up world '{world.Id}': {ex.Message}");
        }
    }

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
