// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace Carbon.Testing;

/// <summary>A clock whose delays end only when the test moves it past them.</summary>
/// <param name="start">What the clock reads until it is moved.</param>
internal sealed class TimerClock(DateTimeOffset start) : TimeProvider
{
    private readonly List<ManualTimer> _timers = [];
    private readonly Channel<bool> _armed = Channel.CreateUnbounded<bool>();
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ManualTimer timer = new(this, callback, state);
        this.Arm(timer, dueTime);
        return timer;
    }

    /// <summary>Waits until something starts a delay on this clock, or starts one again.</summary>
    public Task NextTimerAsync() => Eventually.CompletesAsync(_armed.Reader.ReadAsync().AsTask(), "a delay is started on the clock");

    public void Advance(TimeSpan by)
    {
        _now += by;
        ManualTimer[] due;
        lock (_timers)
        {
            due = [.. _timers.Where(t => t.Due <= _now)];
            _ = _timers.RemoveAll(t => t.Due <= _now);
        }

        foreach (ManualTimer timer in due)
        {
            timer.Fire();
        }
    }

    // A timer with no due time waits for nothing until it is given one.
    private void Arm(ManualTimer timer, TimeSpan dueTime)
    {
        bool armed = dueTime != Timeout.InfiniteTimeSpan;
        lock (_timers)
        {
            _ = _timers.Remove(timer);
            if (armed)
            {
                timer.Due = _now + dueTime;
                _timers.Add(timer);
            }
        }

        if (armed)
        {
            _ = _armed.Writer.TryWrite(true);
        }
    }

    private sealed class ManualTimer(TimerClock clock, TimerCallback callback, object? state) : ITimer
    {
        private bool _disposed;

        public DateTimeOffset Due { get; set; }

        public void Fire()
        {
            if (!_disposed)
            {
                callback(state);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (_disposed)
            {
                return false;
            }

            clock.Arm(this, dueTime);
            return true;
        }

        public void Dispose() => _disposed = true;

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
