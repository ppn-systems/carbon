// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.LoadBots;

/// <summary>The host the tool starts for itself, on a throw-away world under <c>directory</c>.</summary>
internal sealed class HostProcess : IDisposable
{
    private const string ReadyMarker = "Carbon.Host ready";

    private readonly Process _process;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Queue<string> _tail = new();
    private readonly StreamWriter _log;
    private HostReport? _report;
    private int _errors;
    private bool _disposed;

    private HostProcess(Process process, string logPath, ushort tcpPort)
    {
        _process = process;
        _log = new StreamWriter(logPath) { AutoFlush = true };
        this.TcpPort = tcpPort;
    }

    public ushort TcpPort { get; }

    public bool HasExited => _process.HasExited;

    /// <summary>Error and critical log lines the host wrote.</summary>
    public int Errors => Volatile.Read(ref _errors);

    public static async Task<HostProcess> StartAsync(string directory, int? loadBots, int warmupSeconds, CancellationToken ct)
    {
        // Every bot comes from the loopback address, so the limits the server keeps per address are lifted for them.
        if (loadBots is { } bots)
        {
            WriteRateLimits(directory, bots);
        }

        ushort tcpPort = FreePort(SocketType.Stream, ProtocolType.Tcp);
        ProcessStartInfo start = StartInfo(directory, loadBots, warmupSeconds, tcpPort);

        Process process = new() { StartInfo = start };
        HostProcess host = new(process, Path.Combine(directory, "host.log"), tcpPort);
        process.OutputDataReceived += (_, e) => host.OnLine(e.Data);
        process.ErrorDataReceived += (_, e) => host.OnLine(e.Data);
        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => host._ready.TrySetException(new InvalidOperationException("The host stopped before it was ready."));
        _ = process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await host._ready.Task.WaitAsync(TimeSpan.FromMinutes(2), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            host.Dispose();
            throw;
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException)
        {
            string tail = host.Tail();
            host.Dispose();
            throw new InvalidOperationException($"{ex.Message}{Environment.NewLine}{tail}");
        }

        return host;
    }

    /// <summary>How the host of one run is started.</summary>
    internal static ProcessStartInfo StartInfo(string directory, int? loadBots, int warmupSeconds, ushort tcpPort)
    {
        // Under a test runner the current process is not this assembly, so the host is always started through dotnet.
        ProcessStartInfo start = new(Environment.ProcessPath is { } self && IsDotnet(self) ? self : "dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(typeof(HostProcess).Assembly.Location);
        start.ArgumentList.Add(HostRole.Verb);
        start.ArgumentList.Add(warmupSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));

        // Nothing of the developer's own server leaks into the run, and the run leaves nothing behind.
        foreach (string name in new List<string>(start.Environment.Keys))
        {
            if (name.StartsWith("CARBON_", StringComparison.Ordinal) || name.StartsWith("NALIX_", StringComparison.Ordinal))
            {
                _ = start.Environment.Remove(name);
            }
        }

        start.Environment["NALIX_BASE_PATH"] = directory;
        start.Environment["CARBON_DB_CONNECTION"] = $"Data Source={Path.Combine(directory, "world.db")}";
        start.Environment["CARBON_TCP_PORT"] = tcpPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["CARBON_UDP_PORT"] = FreePort(SocketType.Dgram, ProtocolType.Udp).ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["CARBON_WS_PORT"] = "0";
        start.Environment["CARBON_CONFIG_HOT_RELOAD"] = "0";
        if (loadBots is not null)
        {
            start.Environment["CARBON_MAX_REGISTRATIONS_PER_ADDRESS"] = "0";
        }

        // The host leaves when the tool is gone, however the tool ended.
        start.Environment["CARBON_PARENT_PID"] = Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.WorkingDirectory = directory;
        return start;
    }

    /// <summary>Resident memory of the host, or 0 once it has exited.</summary>
    public long ResidentBytes()
    {
        _process.Refresh();
        return _process.HasExited ? 0L : _process.WorkingSet64;
    }

    /// <summary>Stops the host the way an operator does and returns what it measured.</summary>
    public async Task<HostReport?> StopAsync()
    {
        if (!_process.HasExited)
        {
            await _process.StandardInput.WriteLineAsync("/stop").ConfigureAwait(false);
            await _process.StandardInput.FlushAsync().ConfigureAwait(false);
        }

        using CancellationTokenSource timeout = new(TimeSpan.FromMinutes(1));
        try
        {
            // Also waits for the output to be read to its end, so the report line has arrived.
            await _process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _process.Kill(entireProcessTree: true);
        }

        return _report;
    }

    public string Tail()
    {
        lock (_tail)
        {
            return string.Join(Environment.NewLine, _tail);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
        }

        _process.Dispose();
        lock (_tail)
        {
            _log.Dispose();
        }
    }

    /// <summary>
    /// The server limits requests per client address (Nalix <c>[TokenBucket]</c>), and every bot has the same one. The
    /// throw-away server gets the shipped budget once per bot, which is what it would allow that many addresses.
    /// </summary>
    private static void WriteRateLimits(string directory, int bots)
    {
        string config = Path.Combine(directory, "config");
        _ = Directory.CreateDirectory(config);
        File.WriteAllText(
            Path.Combine(config, "server.ini"),
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"[TokenBucket]{Environment.NewLine}CapacityTokens = {64 * bots}{Environment.NewLine}RefillTokensPerSecond = {32 * bots}{Environment.NewLine}"));
    }

    private static bool IsDotnet(string path) =>
        string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase);

    private static ushort FreePort(SocketType type, ProtocolType protocol)
    {
        using Socket socket = new(AddressFamily.InterNetwork, type, protocol);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)socket.LocalEndPoint!).Port;
    }

    private void OnLine(string? line)
    {
        if (line is null)
        {
            return;
        }

        if (HostReport.TryParse(line, out HostReport report))
        {
            _report = report;
        }

        if (line.StartsWith("fail:", StringComparison.Ordinal) || line.StartsWith("crit:", StringComparison.Ordinal))
        {
            _ = Interlocked.Increment(ref _errors);
        }

        if (line.Contains(ReadyMarker, StringComparison.Ordinal))
        {
            _ = _ready.TrySetResult();
        }

        lock (_tail)
        {
            if (_log.BaseStream.CanWrite)
            {
                _log.WriteLine(line);
            }

            _tail.Enqueue(line);
            if (_tail.Count > 40)
            {
                _ = _tail.Dequeue();
            }
        }
    }
}
