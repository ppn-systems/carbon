// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Contracts.Common.Seasons;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// The event state every world of one server shares (ADR-109 D6): the administrator's switch, held in memory only, and
/// what each character's connection was last told, so a move between worlds does not repeat the line.
/// </summary>
public sealed class SeasonSwitch
{
    private volatile int _forced = -1;

    /// <summary>Gets the season an administrator forced (<see cref="SeasonKind.None"/> forces none), or <see langword="null"/> for the calendar.</summary>
    public SeasonKind? Forced => _forced < 0 ? null : (SeasonKind)_forced;

    internal ConcurrentDictionary<Guid, (ulong ConnectionId, SeasonKind Season)> Told { get; } = new();

    /// <summary>Forces <paramref name="season"/>, or follows the calendar again with <see langword="null"/>.</summary>
    public void Force(SeasonKind? season) => _forced = season is { } value ? (int)value : -1;
}
