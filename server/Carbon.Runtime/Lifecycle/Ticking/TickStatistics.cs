// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Primitives.Time;

namespace Carbon.Runtime.Lifecycle.Ticking;

/// <summary>
/// Times of the last minute's ticks and of the saves. The tick thread records into fixed buffers without allocating;
/// other threads read.
/// </summary>
internal sealed class TickStatistics : IFlushObserver
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly long _interval;
    private readonly long[] _durations;
    private readonly long[] _lates;
    private readonly long[] _lost;
    private readonly long[] _sorted;
    private int _next;
    private int _count;
    private long _pendingLost;
    private long _total;
    private long _lastGoodSave;
    private long _failingSince;
    private bool _hasSaved;
    private bool _isFailing;

    /// <summary>Initializes a new instance of the <see cref="TickStatistics"/> class.</summary>
    /// <param name="tickRate">Ticks a second.</param>
    /// <param name="time">Clock.</param>
    public TickStatistics(int tickRate, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _time = time;
        _interval = Math.Max(1L, time.TimestampFrequency / tickRate);
        _durations = new long[SimulationTicks.Whole(60UL, (ulong)tickRate)];
        _lates = new long[_durations.Length];
        _lost = new long[_durations.Length];
        _sorted = new long[_durations.Length];
    }

    /// <summary>Gets how many ticks have run.</summary>
    public long TotalTicks => Interlocked.Read(ref _total);

    /// <summary>The time to hand back to <see cref="RecordTick"/>.</summary>
    public long Timestamp() => _time.GetTimestamp();

    /// <summary>
    /// Records the tick that started at <paramref name="started"/>, <paramref name="late"/> after it was due, and ends now.
    /// </summary>
    public void RecordTick(long started, TimeSpan late = default)
    {
        long ended = _time.GetTimestamp();
        lock (_gate)
        {
            _durations[_next] = ended - started;
            _lates[_next] = late.Ticks;
            _lost[_next] = _pendingLost;
            _pendingLost = 0;
            _next = (_next + 1) % _durations.Length;
            _count = Math.Min(_count + 1, _durations.Length);
        }

        _ = Interlocked.Increment(ref _total);
    }

    /// <summary>Records ticks dropped before the next one that runs.</summary>
    public void RecordLost(long ticks)
    {
        lock (_gate)
        {
            _pendingLost += ticks;
        }
    }

    /// <summary>Sums up the recorded ticks.</summary>
    public TickReport Report()
    {
        lock (_gate)
        {
            if (_count == 0)
            {
                return default;
            }

            long sum = 0;
            long lost = _pendingLost;
            int overruns = 0;
            for (int i = 0; i < _count; i++)
            {
                long duration = _durations[i];
                _sorted[i] = duration;
                sum += duration;
                lost += _lost[i];
                if (duration > _interval)
                {
                    overruns++;
                }
            }

            Array.Sort(_sorted, 0, _count);
            int p99 = (((_count * 99) + 99) / 100) - 1;
            double averageMs = this.Milliseconds(sum) / _count;
            double p99Ms = this.Milliseconds(_sorted[p99]);
            double maxMs = this.Milliseconds(_sorted[_count - 1]);

            Array.Copy(_lates, _sorted, _count);
            Array.Sort(_sorted, 0, _count);
            return new TickReport(
                _count,
                averageMs,
                p99Ms,
                maxMs,
                overruns,
                lost,
                TimeSpan.FromTicks(_sorted[p99]).TotalMilliseconds,
                TimeSpan.FromTicks(_sorted[_count - 1]).TotalMilliseconds);
        }
    }

    /// <inheritdoc/>
    public void FlushCompleted(TimeSpan duration, bool succeeded)
    {
        long now = _time.GetTimestamp();
        lock (_gate)
        {
            if (succeeded)
            {
                _lastGoodSave = now;
                _hasSaved = true;
                _isFailing = false;
            }
            else if (!_isFailing)
            {
                _isFailing = true;
                _failingSince = now;
            }

            this.LastFlushDuration = duration;
        }
    }

    /// <summary>Gets how long the last save took.</summary>
    public TimeSpan LastFlushDuration { get; private set; }

    /// <summary>How long ago a save last succeeded; <see langword="null"/> before the first one.</summary>
    public TimeSpan? LastGoodSaveAge()
    {
        lock (_gate)
        {
            return _hasSaved ? _time.GetElapsedTime(_lastGoodSave) : null;
        }
    }

    /// <summary>How long every save has failed; zero when the last one succeeded.</summary>
    public TimeSpan SavesFailingFor()
    {
        lock (_gate)
        {
            return _isFailing ? _time.GetElapsedTime(_failingSince) : TimeSpan.Zero;
        }
    }

    private double Milliseconds(long timestamps) => timestamps * 1000.0 / _time.TimestampFrequency;
}
