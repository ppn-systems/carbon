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

    public override DateTimeOffset GetUtcNow()
    {
        lock (_timers)
        {
            return _now;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ManualTimer timer;
        lock (_timers)
        {
            timer = new(callback, state, _now + dueTime);
            _timers.Add(timer);
        }

        _ = _armed.Writer.TryWrite(true);
        return timer;
    }

    /// <summary>Waits until something starts a delay on this clock.</summary>
    public Task NextTimerAsync() => Eventually.CompletesAsync(_armed.Reader.ReadAsync().AsTask(), "a delay is started on the clock");

    public void Advance(TimeSpan by)
    {
        ManualTimer[] due;
        lock (_timers)
        {
            _now += by;
            due = [.. _timers.Where(t => t.Due <= _now)];
            _ = _timers.RemoveAll(t => t.Due <= _now);
        }

        // Outside the lock: a callback may ask the clock, or wait for a thread that does.
        foreach (ManualTimer timer in due)
        {
            timer.Fire();
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset due) : ITimer
    {
        private bool _disposed;

        public DateTimeOffset Due => due;

        public void Fire()
        {
            if (!_disposed)
            {
                callback(state);
            }
        }

        public bool Change(TimeSpan dueTime, TimeSpan period) => !_disposed;

        public void Dispose() => _disposed = true;

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
