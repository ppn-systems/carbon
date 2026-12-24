// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Carbon.Host.Lifecycle;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A local world is open in one host at a time (<see cref="WorldLock"/>).</summary>
public sealed class HostWorldLockTests : IDisposable
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("carbon-worldlock-");

    private string Database => Path.Combine(_directory.FullName, "world.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _directory.Delete(recursive: true);
    }

    [Fact]
    public async Task TryAcquireAsync_HeldElsewhere_GivesUpAfterTheWait()
    {
        using FileStream? first = await WorldLock.TryAcquireAsync("Data Source=" + this.Database, TimeSpan.Zero).ConfigureAwait(true);
        using FileStream? second = await WorldLock.TryAcquireAsync("Data Source=" + this.Database, TimeSpan.FromMilliseconds(200)).ConfigureAwait(true);

        first.Should().NotBeNull();
        second.Should().BeNull();
    }

    [Fact]
    public async Task TryAcquireAsync_OldHostFinishesWithinTheWait_Acquires()
    {
        FileStream? old = await WorldLock.TryAcquireAsync("Data Source=" + this.Database, TimeSpan.Zero).ConfigureAwait(true);
        Task<FileStream?> next = WorldLock.TryAcquireAsync("Data Source=" + this.Database, s_timeout);
        next.IsCompleted.Should().BeFalse("the old host still holds the world");

        await old!.DisposeAsync().ConfigureAwait(true);

        using FileStream? acquired = await next.WaitAsync(s_timeout).ConfigureAwait(true);
        acquired.Should().NotBeNull();
    }

    [Fact]
    public async Task TryAcquireAsync_LockFileLeftByACrashedHost_DoesNotLock()
    {
        await File.WriteAllTextAsync(this.Database + WorldLock.FileSuffix, "left behind").ConfigureAwait(true);

        using FileStream? acquired = await WorldLock.TryAcquireAsync("Data Source=" + this.Database, TimeSpan.Zero).ConfigureAwait(true);

        acquired.Should().NotBeNull("the open handle is the lock, not the file");
    }

    [LinuxAndMacFact]
    public async Task SecondHost_OnTheSameWorld_ExitsWithItsOwnCodeAndTouchesNothing()
    {
        ConcurrentQueue<string> firstLog = new();
        ConcurrentQueue<string> secondLog = new();
        using Process first = new();
        using Process second = new();
        bool firstStarted = false;
        bool secondStarted = false;
        try
        {
            TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            firstStarted = this.Start(first, firstLog, ready);
            await Task.WhenAny(ready.Task, first.WaitForExitAsync()).WaitAsync(s_timeout).ConfigureAwait(true);
            ready.Task.IsCompleted.Should().BeTrue("the first host must start; its log:\n{0}", string.Join('\n', firstLog));

            // Frozen, so that whatever changes from here on is the second host's doing. It keeps the lock.
            await SignalAsync("-STOP", first.Id).ConfigureAwait(true);
            string before = this.Fingerprint();

            secondStarted = this.Start(second, secondLog, ready: null);
            await second.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);

            second.ExitCode.Should().Be(WorldLock.AlreadyOpenExitCode, "its log:\n{0}", string.Join('\n', secondLog));
            this.Fingerprint().Should().Be(before);
        }
        finally
        {
            if (firstStarted)
            {
                first.Kill(entireProcessTree: true);
                await first.WaitForExitAsync().ConfigureAwait(true);
            }

            if (secondStarted && !second.HasExited)
            {
                second.Kill(entireProcessTree: true);
                await second.WaitForExitAsync().ConfigureAwait(true);
            }
        }
    }

    private bool Start(Process host, ConcurrentQueue<string> log, TaskCompletionSource? ready)
    {
        ProcessStartInfo start = host.StartInfo;
        start.FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Carbon.Host.dll"));
        start.ArgumentList.Add("--singleplayer");
        start.WorkingDirectory = _directory.FullName;
        start.UseShellExecute = false;
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.Environment["HOME"] = _directory.FullName;
        start.Environment["XDG_CONFIG_HOME"] = _directory.FullName;
        start.Environment["XDG_DATA_HOME"] = _directory.FullName;
        start.Environment["CARBON_SINGLEPLAYER_SECRET"] = "world-lock-test-secret";
        start.Environment["CARBON_DB_PROVIDER"] = "sqlite";
        start.Environment["CARBON_DB_CONNECTION"] = "Data Source=" + this.Database;
        start.Environment["CARBON_CONFIG_DIR"] = RepositoryPaths.ConfigDirectory;
        int port = FreeTcpPort();
        start.Environment["CARBON_TCP_PORT"] = port.ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreeUdpPort().ToString(CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";

        host.OutputDataReceived += (_, e) => Record(e.Data);
        host.ErrorDataReceived += (_, e) => Record(e.Data);
        bool started = host.Start();
        host.BeginOutputReadLine();
        host.BeginErrorReadLine();
        return started;

        void Record(string? line)
        {
            if (line is null)
            {
                return;
            }

            log.Enqueue(line);
            if (line.StartsWith("CARBON_HOST_READY", StringComparison.Ordinal))
            {
                _ = ready?.TrySetResult();
            }
        }
    }

    // The database and SQLite's write-ahead log: what a host that opened the world would change.
    private string Fingerprint() => Hash(this.Database) + "/" + Hash(this.Database + "-wal");

    private static string Hash(string path)
    {
        if (!File.Exists(path))
        {
            return "absent";
        }

        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static int FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static int FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }

    private static async Task SignalAsync(string signal, int processId)
    {
        using Process kill = Process.Start("kill", [signal, processId.ToString(CultureInfo.InvariantCulture)]);
        await kill.WaitForExitAsync().WaitAsync(s_timeout).ConfigureAwait(true);
    }

    private sealed class LinuxAndMacFactAttribute : FactAttribute
    {
        public LinuxAndMacFactAttribute()
        {
            if (OperatingSystem.IsWindows())
            {
                this.Skip = "Windows cannot freeze the first host with a signal.";
            }
        }
    }
}
