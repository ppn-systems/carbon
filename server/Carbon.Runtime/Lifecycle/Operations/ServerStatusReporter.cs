// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Runtime.Lifecycle.Ticking;
using Carbon.Simulation.Clock;
using Microsoft.Extensions.Logging;

namespace Carbon.Runtime.Lifecycle.Operations;

/// <summary>
/// Says how the server is doing: a line in the log every minute, a warning when ticks or saves go wrong and the answer to
/// <c>/status</c>.
/// </summary>
internal sealed class ServerStatusReporter : IServerStatusPort
{
    private static readonly TimeSpan s_reportEvery = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_saveFailureLimit = TimeSpan.FromSeconds(60);

    // Ten seconds of ticks, a sixth of the minute TickStatistics keeps: one overrun among the first few of a busy start
    // is no share to speak of, while a server that stays slow is still warned of within seconds.
    private const int TicksToJudge = FixedTickClock.WorldTickRate * 10;

    private readonly TickStatistics _ticks;
    private readonly Func<int> _players;
    private readonly Func<int> _connections;
    private readonly Func<UnsavedWorldRows> _unsaved;
    private readonly Func<int> _unsavedSocial;
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private long _lastReport;
    private long _lastWarning;
    private bool _hasWarned;

    /// <summary>Initializes a new instance of the <see cref="ServerStatusReporter"/> class.</summary>
    /// <param name="ticks">Tick and save times.</param>
    /// <param name="players">Characters in a world.</param>
    /// <param name="connections">Open connections.</param>
    /// <param name="unsaved">What of the worlds no save has written, counted as the last line of a failed stop counts it.</param>
    /// <param name="unsavedSocial">Friend and guild saves queued and not yet written.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">Clock.</param>
    public ServerStatusReporter(
        TickStatistics ticks,
        Func<int> players,
        Func<int> connections,
        Func<UnsavedWorldRows> unsaved,
        Func<int> unsavedSocial,
        ILogger logger,
        TimeProvider time)
    {
        _ticks = ticks ?? throw new ArgumentNullException(nameof(ticks));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _unsaved = unsaved ?? throw new ArgumentNullException(nameof(unsaved));
        _unsavedSocial = unsavedSocial ?? throw new ArgumentNullException(nameof(unsavedSocial));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _lastReport = time.GetTimestamp();
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> DescribeStatus()
    {
        TickReport ticks = _ticks.Report();
        TimeSpan? saveAge = _ticks.LastGoodSaveAge();
        CultureInfo inv = CultureInfo.InvariantCulture;
        UnsavedWorldRows unsaved = _unsaved();
        return
        [
            string.Create(inv, $"players={_players()} connections={_connections()} memory={Environment.WorkingSet / (1024 * 1024)}MB"),
            string.Create(inv, $"tick_avg={ticks.AverageMs:F2}ms tick_p99={ticks.P99Ms:F2}ms tick_max={ticks.MaxMs:F2}ms overruns={ticks.Overruns}/{ticks.Count} ticks_lost={ticks.Lost} tick_late_p99={ticks.LateP99Ms:F2}ms tick_late_max={ticks.LateMaxMs:F2}ms"),
            string.Create(inv, $"last_save_age={(saveAge is { } age ? string.Create(inv, $"{age.TotalSeconds:F0}s") : "none")} last_save_took={_ticks.LastFlushDuration.TotalMilliseconds:F0}ms unsaved_characters={unsaved.Characters} unsaved_chunks={unsaved.Chunks} unsaved_social={_unsavedSocial()}"),
        ];
    }

    /// <summary>Does what is due. Call about once a second, off the tick thread.</summary>
    public void Step()
    {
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

    private void Warn()
    {
        if (_hasWarned && _time.GetElapsedTime(_lastWarning) < s_reportEvery)
        {
            return;
        }

        TickReport ticks = _ticks.Report();
        bool slow = ticks.Count >= TicksToJudge && ticks.Overruns * 20 > ticks.Count;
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
