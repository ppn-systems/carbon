// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence;

namespace Carbon.Abstractions.Identity;

/// <summary>The order a list of heroes is told in (ADR-204 D2): the one played last first, then by name.</summary>
public sealed class HeroOrder : IComparer<CharacterRecord>
{
    /// <summary>Gets the order.</summary>
    public static HeroOrder LastPlayedFirst { get; } = new();

    /// <inheritdoc/>
    public int Compare(CharacterRecord? x, CharacterRecord? y)
    {
        if (x is null || y is null)
        {
            return Comparer<object?>.Default.Compare(x, y);
        }

        int played = y.LastOnlineUtcMs.CompareTo(x.LastOnlineUtcMs);
        return played != 0 ? played : string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
    }
}
