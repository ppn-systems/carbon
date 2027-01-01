// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using Carbon.Hosting.Lifecycle.Ticking;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Lifecycle.Operations;

/// <summary>
/// The file the container's health check reads. It is rewritten only after the tick counter moved, so a stuck world lets it
/// grow old.
/// </summary>
internal sealed class HeartbeatFile
{
    private static readonly TimeSpan s_beatEvery = TimeSpan.FromSeconds(5);

    private readonly TickStatistics _ticks;
    private readonly ILogger _logger;
    private readonly string _path;
    private readonly TimeProvider _time;
    private long _lastBeat;
    private long _beatenTicks;

    /// <summary>Initializes a new instance of the <see cref="HeartbeatFile"/> class.</summary>
    /// <param name="ticks">Counts the ticks.</param>
    /// <param name="path">The file to write.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="time">Clock.</param>
    public HeartbeatFile(TickStatistics ticks, string path, ILogger logger, TimeProvider time)
    {
        _ticks = ticks ?? throw new ArgumentNullException(nameof(ticks));
        _path = path ?? throw new ArgumentNullException(nameof(path));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Gets where the dedicated server writes it; the compose health check reads this file.</summary>
    public static string DefaultPath => Path.Combine(Path.GetTempPath(), "carbon-heartbeat");

    /// <summary>Writes the file when it is due. Call about once a second, off the tick thread.</summary>
    public void Step()
    {
        long ticks = _ticks.TotalTicks;
        if (ticks == _beatenTicks || (_beatenTicks != 0 && _time.GetElapsedTime(_lastBeat) < s_beatEvery))
        {
            return;
        }

        _beatenTicks = ticks;
        _lastBeat = _time.GetTimestamp();
        try
        {
            File.WriteAllText(_path, ticks.ToString(CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "The heartbeat file {Path} was not written.", _path);
        }
    }
}
