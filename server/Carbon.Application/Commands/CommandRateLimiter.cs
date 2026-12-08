// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.Commands;

/// <summary>
/// Per-connection sliding-window rate limiter protecting slash command dispatch (ADR-065).
/// </summary>
public sealed class CommandRateLimiter
{
    private const int RateWindowMaxCommands = 8;
    private static readonly TimeSpan s_rateWindow = TimeSpan.FromSeconds(4);

    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<ulong, RateBucket> _buckets = new();

    /// <summary>Initializes a new instance of the <see cref="CommandRateLimiter"/> class.</summary>
    public CommandRateLimiter(TimeProvider? time = null) =>
        _time = time ?? TimeProvider.System;

    /// <summary>Consumes one rate-limit slot for <paramref name="connectionId"/> if within window bounds.</summary>
    public bool TryConsume(ulong connectionId)
    {
        DateTimeOffset now = _time.GetUtcNow();
        RateBucket bucket = _buckets.GetOrAdd(connectionId, static _ => new RateBucket());
        return bucket.TryConsume(now);
    }

    /// <summary>Removes rate-limit state when <paramref name="connectionId"/> disconnects.</summary>
    public void ClearConnection(ulong connectionId) =>
        _ = _buckets.TryRemove(connectionId, out _);

    private sealed class RateBucket
    {
        private readonly Queue<DateTimeOffset> _timestamps = new(RateWindowMaxCommands);
        private readonly Lock _gate = new();

        public bool TryConsume(DateTimeOffset now)
        {
            lock (_gate)
            {
                DateTimeOffset cutoff = now - s_rateWindow;
                while (_timestamps.Count > 0 && _timestamps.Peek() <= cutoff)
                {
                    _ = _timestamps.Dequeue();
                }

                if (_timestamps.Count >= RateWindowMaxCommands)
                {
                    return false;
                }

                _timestamps.Enqueue(now);
                return true;
            }
        }
    }
}
