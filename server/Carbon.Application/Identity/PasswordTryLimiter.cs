// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Carbon.Application.Identity;

/// <summary>
/// Allows each account <see cref="MaxTries"/> password checks of a <see cref="Carbon.Contracts.Identity.C2S.PasswordChangeRequest"/>
/// per <see cref="Window"/>, right or wrong (ADR-127 D3). Memory only and thread-safe.
/// </summary>
internal sealed class PasswordTryLimiter
{
    /// <summary>Tries an account has in one <see cref="Window"/>.</summary>
    public const int MaxTries = 5;

    private const int PruneAbove = 10_000;

    /// <summary>Time over which the tries are counted, from the first of them.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly ConcurrentDictionary<Guid, Tries> _tries = new();

    /// <summary>Takes one try, or returns <see langword="false"/> when the window has none left.</summary>
    public bool TryTake(Guid accountId, DateTimeOffset now)
    {
        if (_tries.Count >= PruneAbove)
        {
            this.Prune(now);
        }

        Tries taken = _tries.AddOrUpdate(
            accountId,
            static (_, at) => new Tries(1, at),
            static (_, current, at) => at - current.WindowStart >= Window
                ? new Tries(1, at)
                : current with { Count = Math.Min(current.Count + 1, MaxTries + 1) },
            now);
        return taken.Count <= MaxTries;
    }

    private void Prune(DateTimeOffset now)
    {
        foreach (KeyValuePair<Guid, Tries> entry in _tries)
        {
            if (now - entry.Value.WindowStart >= Window)
            {
                _ = _tries.TryRemove(entry);
            }
        }
    }

    private readonly record struct Tries(int Count, DateTimeOffset WindowStart);
}
