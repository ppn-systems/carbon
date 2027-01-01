// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Primitives.Time;

namespace Carbon.Hosting.Lifecycle.Ticking;

/// <summary>
/// Times of the last minute's ticks and of the saves. The tick thread records into fixed buffers without allocating;
/// other threads read.
/// </summary>
internal sealed class TickStatistics : IFlushObserver
{
    private readonly Lock _gate = new();
    private readonly TimeProvider _time;
    private readonly long _interval;
    private readonly long[] _starts;
    private readonly long[] _durations;
    private readonly long[] _sorted;
    private int _next;
    private int _count;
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
        _starts = new long[SimulationTicks.Whole(60UL, (ulong)tickRate)];
        _durations = new long[_starts.Length];
        _sorted = new long[_starts.Length];
    }

    /// <summary>Gets how many ticks have run.</summary>
    public long TotalTicks => Interlocked.Read(ref _total);

    /// <summary>The time to hand back to <see cref="RecordTick"/>.</summary>
    public long Timestamp() => _time.GetTimestamp();

    /// <summary>Records the tick that started at <paramref name="started"/> and ends now.</summary>
    public void RecordTick(long started)
    {
        long ended = _time.GetTimestamp();
        lock (_gate)
        {
            _starts[_next] = started;
            _durations[_next] = ended - started;
            _next = (_next + 1) % _starts.Length;
            _count = Math.Min(_count + 1, _starts.Length);
        }

        _ = Interlocked.Increment(ref _total);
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
            int overruns = 0;
            for (int i = 0; i < _count; i++)
            {
                long duration = _durations[i];
                _sorted[i] = duration;
                sum += duration;
                if (duration > _interval)
                {
                    overruns++;
                }
            }

            Array.Sort(_sorted, 0, _count);
            int p99 = (((_count * 99) + 99) / 100) - 1;

            // The oldest tick still held; one tick of grace for the one that is due now.
            long oldest = _starts[_count < _starts.Length ? 0 : _next];
            long due = (_time.GetTimestamp() - oldest) / _interval;
            return new TickReport(
                _count,
                this.Milliseconds(sum) / _count,
                this.Milliseconds(_sorted[p99]),
                this.Milliseconds(_sorted[_count - 1]),
                overruns,
                Math.Max(0L, due - _count));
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
