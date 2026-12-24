// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Abstractions.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Says how the server is doing: a line in the log every minute, a warning when ticks or saves go wrong, the answer to
/// <c>/status</c> and the heartbeat file the container's health check reads.
/// </summary>
internal sealed class ServerStatusReporter : IServerStatusPort
{
    private static readonly TimeSpan s_reportEvery = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_beatEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan s_saveFailureLimit = TimeSpan.FromSeconds(60);

    private readonly TickStatistics _ticks;
    private readonly Func<int> _players;
    private readonly Func<int> _connections;
    private readonly Func<int> _pendingSaves;
    private readonly ILogger _logger;
    private readonly string? _heartbeatPath;
    private readonly TimeProvider _time;
    private long _lastReport;
    private long _lastWarning;
    private long _lastBeat;
    private long _beatenTicks;
    private bool _hasWarned;

    /// <summary>Initializes a new instance of the <see cref="ServerStatusReporter"/> class.</summary>
    /// <param name="ticks">Tick and save times.</param>
    /// <param name="players">Characters in a world.</param>
    /// <param name="connections">Open connections.</param>
    /// <param name="pendingSaves">Saves queued and not yet written.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="heartbeatPath">The heartbeat file, or <see langword="null"/> for none.</param>
    /// <param name="time">Clock.</param>
    public ServerStatusReporter(
        TickStatistics ticks,
        Func<int> players,
        Func<int> connections,
        Func<int> pendingSaves,
        ILogger logger,
        string? heartbeatPath,
        TimeProvider time)
    {
        _ticks = ticks ?? throw new ArgumentNullException(nameof(ticks));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _pendingSaves = pendingSaves ?? throw new ArgumentNullException(nameof(pendingSaves));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _heartbeatPath = heartbeatPath;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _lastReport = time.GetTimestamp();
    }

    /// <summary>Gets where the dedicated server writes its heartbeat; the compose health check reads this file.</summary>
    public static string DefaultHeartbeatPath => Path.Combine(Path.GetTempPath(), "carbon-heartbeat");

    /// <inheritdoc/>
    public IReadOnlyList<string> DescribeStatus()
    {
        TickReport ticks = _ticks.Report();
        TimeSpan? saveAge = _ticks.LastGoodSaveAge();
        CultureInfo inv = CultureInfo.InvariantCulture;
        return
        [
            string.Create(inv, $"players={_players()} connections={_connections()} memory={Environment.WorkingSet / (1024 * 1024)}MB"),
            string.Create(inv, $"tick_avg={ticks.AverageMs:F2}ms tick_p99={ticks.P99Ms:F2}ms tick_max={ticks.MaxMs:F2}ms overruns={ticks.Overruns}/{ticks.Count} ticks_lost={ticks.Lost}"),
            string.Create(inv, $"last_save_age={(saveAge is { } age ? string.Create(inv, $"{age.TotalSeconds:F0}s") : "none")} last_save_took={_ticks.LastFlushDuration.TotalMilliseconds:F0}ms pending_saves={_pendingSaves()}"),
        ];
    }

    /// <summary>Does what is due. Call about once a second, off the tick thread.</summary>
    public void Step()
    {
        this.Beat();
        this.Warn();
        if (_time.GetElapsedTime(_lastReport) >= s_reportEvery)
        {
            _lastReport = _time.GetTimestamp();
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Status: {Status}", string.Join(' ', this.DescribeStatus()));
            }
        }
    }

    // Written only after the tick counter moved: a stuck world lets the file grow old.
    private void Beat()
    {
        long ticks = _ticks.TotalTicks;
        if (_heartbeatPath is null || ticks == _beatenTicks || (_beatenTicks != 0 && _time.GetElapsedTime(_lastBeat) < s_beatEvery))
        {
            return;
        }

        _beatenTicks = ticks;
        _lastBeat = _time.GetTimestamp();
        try
        {
            File.WriteAllText(_heartbeatPath, ticks.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "The heartbeat file {Path} was not written.", _heartbeatPath);
        }
    }

    private void Warn()
    {
        if (_hasWarned && _time.GetElapsedTime(_lastWarning) < s_reportEvery)
        {
            return;
        }

        TickReport ticks = _ticks.Report();
        bool slow = ticks.Overruns * 20 > ticks.Count;
        bool unsaved = _ticks.SavesFailingFor() >= s_saveFailureLimit;
        if (!slow && !unsaved)
        {
            return;
        }

        _hasWarned = true;
        _lastWarning = _time.GetTimestamp();
        _logger.LogWarning(
            "The server is unwell: {Overruns} of {Count} ticks in the last minute overran; saves have been failing for {Seconds:F0} s.",
            ticks.Overruns,
            ticks.Count,
            _ticks.SavesFailingFor().TotalSeconds);
    }
}
