// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Series;

/// <summary>Who makes a series of attempts and when, which every attempt's roll is derived from.</summary>
/// <param name="OwnerId">Character or wallet owner id.</param>
/// <param name="Tick">Current server tick.</param>
public readonly record struct SeriesActor(ulong OwnerId, ulong Tick);
