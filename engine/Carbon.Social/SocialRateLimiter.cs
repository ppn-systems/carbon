// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Social;

/// <summary>
/// Sliding-window limit on one player's friend requests, guild invites and applications (ADR-060): at most so many within
/// a window. Not thread-safe; the caller holds the player's gate.
/// </summary>
public sealed class SocialRateLimiter
{
    private readonly Queue<DateTimeOffset> _sent = new();

    /// <summary>Takes one request slot when the window has room.</summary>
    /// <param name="now">Current time.</param>
    /// <param name="maxRequests">Most requests within one window.</param>
    /// <param name="windowSeconds">Length of the window.</param>
    /// <returns><see langword="true"/> when the request may go out.</returns>
    public bool TryTake(DateTimeOffset now, int maxRequests, float windowSeconds)
    {
        TimeSpan window = TimeSpan.FromSeconds(windowSeconds);
        while (_sent.Count > 0 && now - _sent.Peek() >= window)
        {
            _ = _sent.Dequeue();
        }

        if (_sent.Count >= maxRequests)
        {
            return false;
        }

        _sent.Enqueue(now);
        return true;
    }
}
