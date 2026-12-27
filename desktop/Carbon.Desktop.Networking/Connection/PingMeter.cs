// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Networking.Connection;

/// <summary>
/// Asks the server how long a round trip takes: every <see cref="Interval"/> while the link is up, one ping at a time. A
/// ping without an answer within <see cref="Timeout"/> is lost. It decides nothing about the link; the package's
/// keep-alive does. The frame steps and reads it; answers come on the pool.
/// </summary>
internal sealed class PingMeter(IPingTarget target, TimeProvider time)
{
    /// <summary>How long after one ping the next is asked.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    /// <summary>How long an answer is waited for.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private readonly Lock _lock = new();
    private readonly PingHistory _history = new();
    private object? _link;
    private DateTimeOffset _askedAt;
    private bool _hasAsked;
    private PingReading _reading = PingReading.Unknown;

    /// <summary>Gets whether a ping is on its way.</summary>
    public bool IsAsking { get; private set; }

    /// <summary>Gets what there is to show; unknown while the link is broken or being rebuilt, never the old number.</summary>
    public PingReading Reading
    {
        get
        {
            object? link = target.Link;
            lock (_lock)
            {
                return link is not null && ReferenceEquals(link, _link) ? _reading : PingReading.Unknown;
            }
        }
    }

    /// <summary>A frame's step: asks when it is time. It does not wait and allocates nothing in between.</summary>
    public void Step()
    {
        object? link = target.Link;
        DateTimeOffset now = time.GetUtcNow();
        lock (_lock)
        {
            if (!ReferenceEquals(link, _link))
            {
                // A new link or none: what the old one measured says nothing about it.
                _link = link;
                _history.Clear();
                _hasAsked = false;
                _reading = PingReading.Unknown;
            }

            if (link is null)
            {
                return;
            }

            if (_history.Expire(now))
            {
                _reading = _history.Reading();
            }

            if (this.IsAsking || (_hasAsked && now - _askedAt < Interval))
            {
                return;
            }

            this.IsAsking = true;
            _hasAsked = true;
            _askedAt = now;
        }

        // Off the frame's thread from the first instruction: what a ping costs to send is none of the frame's.
        _ = ThreadPool.UnsafeQueueUserWorkItem(static ask => _ = ask.Meter.AskAsync(ask.Link), (Meter: this, Link: link), preferLocal: false);
    }

    private async Task AskAsync(object link)
    {
        double? milliseconds = null;
        try
        {
            using CancellationTokenSource deadline = new(Timeout, time);
            double answer = await target.PingAsync(link, deadline.Token).ConfigureAwait(false);
            if (answer <= Timeout.TotalMilliseconds)
            {
                milliseconds = answer;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // No answer, whatever the reason: the ping is lost, and the link's own keep-alive says what became of it.
        }

        DateTimeOffset now = time.GetUtcNow();
        object? current = target.Link;
        lock (_lock)
        {
            this.IsAsking = false;
            if (!ReferenceEquals(link, _link) || !ReferenceEquals(link, current))
            {
                return;
            }

            if (milliseconds is { } value)
            {
                _history.Answered(now, value);
            }
            else
            {
                _history.Lost(now);
            }

            _ = _history.Expire(now);
            _reading = _history.Reading();
        }
    }
}
