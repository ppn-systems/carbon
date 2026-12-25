// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Combat.War;

/// <summary>
/// Pairs of guilds whose last challenge came to nothing, and when they may try again: either of them, in either direction.
/// Not saved.
/// </summary>
public sealed class GuildWarPauses
{
    private readonly Dictionary<(Guid, Guid), DateTimeOffset> _until = [];

    /// <summary>Makes a pair wait <see cref="GuildWarRules.ChallengeCooldownSeconds"/>.</summary>
    public void Begin(Guid first, Guid second, DateTimeOffset now) =>
        _until[Pair(first, second)] = now.AddSeconds(GuildWarRules.ChallengeCooldownSeconds);

    /// <summary>Gets whether a pair still has to wait.</summary>
    public bool Holds(Guid first, Guid second, DateTimeOffset now) =>
        _until.TryGetValue(Pair(first, second), out DateTimeOffset until) && now < until;

    private static (Guid, Guid) Pair(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);
}
