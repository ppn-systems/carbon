// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Chat.RateLimiting;

/// <summary>A token bucket size: at most <paramref name="Messages"/> lines per <paramref name="Seconds"/> (ADR-058).</summary>
/// <param name="Messages">Bucket capacity.</param>
/// <param name="Seconds">Time to refill the whole bucket.</param>
public readonly record struct ChatRateLimit(int Messages, float Seconds);
