// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.Persistence;

/// <summary>When a store call that failed is tried again by what keeps trying on its own.</summary>
internal static class StoreRetry
{
    /// <summary>The pause before the next try.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(5);
}
