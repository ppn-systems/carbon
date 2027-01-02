// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Treasure;

/// <summary>The great rocks of <c>treasure.json</c> (ADR-228 D2, D3). Server only, as the whole file is.</summary>
public sealed class GreatRockEntry
{
    /// <summary>Gets or sets the pause between a rock splitting and the monster coming out of it, in seconds.</summary>
    public float WarningSeconds { get; set; } = 0.8f;

    /// <summary>Gets or sets what a rock may hold by the strength of its place, weakest band first.</summary>
    public IReadOnlyList<GreatRockBandEntry> Bands { get; set; } = [];
}
