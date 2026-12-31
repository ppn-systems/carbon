// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>What decides whether and how a waiting prop grows or comes back.</summary>
/// <param name="Rules">Regrowth rules: stage durations and durabilities, retry delay.</param>
/// <param name="TickRate">World ticks per second.</param>
/// <param name="IsTileBlocked">Optional check of a world tile (X, Y) the caller knows is occupied.</param>
/// <param name="IsTileWatched">Optional check of whether a living player is within a radius (tiles) of a world tile (X, Y).</param>
public readonly record struct RegrowthConditions(
    PropRegrowthRules Rules,
    int TickRate,
    Func<int, int, bool>? IsTileBlocked,
    Func<int, int, int, bool>? IsTileWatched);
