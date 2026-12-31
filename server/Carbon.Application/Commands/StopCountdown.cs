// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Carbon.Abstractions.World.Lifecycle;

namespace Carbon.Application.Commands;

/// <summary>
/// The announced shutdown behind <c>/stop &lt;seconds&gt;</c> and a delayed SIGTERM: it tells every player how long is left,
/// closes the doors to newcomers in the last minute and stops the host when the time is up. Something must call
/// <see cref="Advance"/> about once a second.
/// </summary>
public sealed class StopCountdown
{
    /// <summary>The shortest delay <c>/stop</c> takes.</summary>
    public const int MinSeconds = 10;

    /// <summary>The longest delay <c>/stop</c> takes.</summary>
    public const int MaxSeconds = 3600;

    /// <summary>How long before the stop newcomers are refused.</summary>
    public const int ClosedSeconds = 60;

    private const string SecondsPlaceholder = "{seconds}";

    private static readonly int[] s_marks = [600, 300, 120, 60, 30, 10, 5];

    private readonly Lock _gate = new();
    private readonly Action<string> _announce;
    private readonly Action _stop;
    private readonly ShutdownDoors _doors;
    private readonly IReadOnlyList<string> _remainingLines;
    private readonly IReadOnlyList<string> _cancelledLines;
    private readonly TimeProvider _time;
    private long _started;
    private int _seconds;
    private int _announced;
    private bool _isRunning;
    private bool _isTerminating;

    /// <summary>Initializes a new instance of the <see cref="StopCountdown"/> class.</summary>
    /// <param name="announce">Sends one server line to every player.</param>
    /// <param name="stop">Stops the host.</param>
    /// <param name="doors">Closed while less than <see cref="ClosedSeconds"/> are left.</param>
    /// <param name="remainingLines">One line per language, with <c>{seconds}</c> where the time left goes.</param>
    /// <param name="cancelledLines">One line per language for a cancelled stop.</param>
    /// <param name="time">Clock.</param>
    public StopCountdown(
        Action<string> announce,
        Action stop,
        ShutdownDoors doors,
        IReadOnlyList<string> remainingLines,
        IReadOnlyList<string> cancelledLines,
        TimeProvider time)
    {
        _announce = announce ?? throw new ArgumentNullException(nameof(announce));
        _stop = stop ?? throw new ArgumentNullException(nameof(stop));
        _doors = doors ?? throw new ArgumentNullException(nameof(doors));
        _remainingLines = remainingLines ?? throw new ArgumentNullException(nameof(remainingLines));
        _cancelledLines = cancelledLines ?? throw new ArgumentNullException(nameof(cancelledLines));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    /// <summary>Starts, or starts again, a stop <paramref name="seconds"/> from now.</summary>
    /// <returns><see langword="false"/> when a SIGTERM notice is running, which nothing may lengthen.</returns>
    public bool Start(int seconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        lock (_gate)
        {
            if (_isTerminating)
            {
                return false;
            }

            this.StartLocked(seconds);
            return true;
        }
    }

    /// <summary>Calls off a running stop and opens the doors again.</summary>
    /// <returns><see langword="false"/> when no stop was running, or the process was told to end.</returns>
    public bool Cancel()
    {
        lock (_gate)
        {
            if (!_isRunning || _isTerminating)
            {
                return false;
            }

            _isRunning = false;
            _doors.IsClosed = false;
            this.AnnounceLocked(_cancelledLines, 0);
            return true;
        }
    }

    /// <summary>The process was told to end: gives players at most <paramref name="noticeSeconds"/>.</summary>
    /// <returns>
    /// <see langword="false"/> when the caller must stop now: there is no notice, or this is the second signal.
    /// </returns>
    public bool TryTerminate(int noticeSeconds)
    {
        lock (_gate)
        {
            if (noticeSeconds <= 0 || _isTerminating)
            {
                return false;
            }

            if (!_isRunning || this.RemainingLocked() > noticeSeconds)
            {
                this.StartLocked(noticeSeconds);
            }

            _isTerminating = true;
            return true;
        }
    }

    /// <summary>Announces the marks that were passed and stops the host when the time is up.</summary>
    public void Advance()
    {
        lock (_gate)
        {
            if (!_isRunning)
            {
                return;
            }

            int remaining = this.RemainingLocked();
            if (remaining <= 0)
            {
                _isRunning = false;
                _doors.IsClosed = true;
                _stop();
                return;
            }

            _doors.IsClosed = remaining <= ClosedSeconds;

            // A late call announces only the nearest of the marks it passed.
            int mark = 0;
            for (int i = 0; i < s_marks.Length; i++)
            {
                if (s_marks[i] >= remaining && s_marks[i] < _announced)
                {
                    mark = s_marks[i];
                }
            }

            if (mark > 0)
            {
                _announced = mark;
                this.AnnounceLocked(_remainingLines, mark);
            }
        }
    }

    private void StartLocked(int seconds)
    {
        _started = _time.GetTimestamp();
        _seconds = seconds;
        _announced = seconds;
        _isRunning = true;
        _doors.IsClosed = seconds <= ClosedSeconds;
        this.AnnounceLocked(_remainingLines, seconds);
    }

    private int RemainingLocked() => (int)Math.Ceiling(_seconds - _time.GetElapsedTime(_started).TotalSeconds);

    private void AnnounceLocked(IReadOnlyList<string> lines, int seconds)
    {
        string text = seconds.ToString(CultureInfo.InvariantCulture);
        for (int i = 0; i < lines.Count; i++)
        {
            _announce(lines[i].Replace(SecondsPlaceholder, text, StringComparison.Ordinal));
        }
    }
}
