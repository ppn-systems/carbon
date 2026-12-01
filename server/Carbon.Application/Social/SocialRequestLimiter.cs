// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Application.Social;

/// <summary>
/// Sliding-window limit on one player's friend requests and guild invites (ADR-060): at most
/// <see cref="SocialRules.MaxRequests"/> within <see cref="SocialRules.RequestWindowSeconds"/>. Not thread-safe; the
/// caller holds the member's gate.
/// </summary>
internal sealed class SocialRequestLimiter
{
    private readonly Queue<DateTimeOffset> _sent = new();

    /// <summary>Takes one request slot when the window has room.</summary>
    /// <param name="now">Current time.</param>
    /// <param name="rules">Limits.</param>
    /// <returns><see langword="true"/> when the request may go out.</returns>
    public bool TryTake(DateTimeOffset now, SocialRules rules)
    {
        TimeSpan window = TimeSpan.FromSeconds(rules.RequestWindowSeconds);
        while (_sent.Count > 0 && now - _sent.Peek() >= window)
        {
            _ = _sent.Dequeue();
        }

        if (_sent.Count >= rules.MaxRequests)
        {
            return false;
        }

        _sent.Enqueue(now);
        return true;
    }
}
