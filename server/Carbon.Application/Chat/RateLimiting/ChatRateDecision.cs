// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Chat.RateLimiting;

/// <summary>What the rate limiter decided for one line (ADR-058).</summary>
public enum ChatRateDecision : byte
{
    /// <summary>The line goes out.</summary>
    Allowed = 0,

    /// <summary>The line is dropped: the sender is over a bucket's limit.</summary>
    RateLimited = 1,

    /// <summary>The line is dropped: the sender is muted (possibly by this very line).</summary>
    Muted = 2,
}
