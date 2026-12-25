// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Host.Tests.Fakes;

/// <summary>A clock whose timers fire only when a test moves it past them.</summary>
internal sealed class TimerClock : TimeProvider
{
    private readonly List<Due> _timers = [];
    private DateTimeOffset _now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow()
    {
        lock (_timers)
        {
            return _now;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_timers)
        {
            Due timer = new(this, callback, state) { At = _now + dueTime };
            _timers.Add(timer);
            return timer;
        }
    }

    public void Advance(TimeSpan by)
    {
        Due[] fired;
        lock (_timers)
        {
            _now += by;
            fired = [.. _timers.FindAll(t => t.At <= _now)];
            _ = _timers.RemoveAll(t => t.At <= _now);
        }

        foreach (Due timer in fired)
        {
            timer.Fire();
        }
    }

    private sealed class Due(TimerClock clock, TimerCallback callback, object? state) : ITimer
    {
        public DateTimeOffset At { get; set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._timers)
            {
                this.At = clock._now + dueTime;
                return true;
            }
        }

        public void Dispose()
        {
            lock (clock._timers)
            {
                _ = clock._timers.Remove(this);
            }
        }

        public ValueTask DisposeAsync()
        {
            this.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
