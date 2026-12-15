// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.LuckyWheel;

/// <summary>
/// JSON shape of <c>resources/config/lucky_wheel_odds.json</c> (server-only, ADR-082).
/// Never shipped inside client binaries and never served over config sync.
/// </summary>
public sealed record LuckyWheelOddsDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the per-wedge roll weights keyed by <c>lucky_wheel.json</c> wedge <c>code</c>.</summary>
    public IReadOnlyList<LuckyWheelWedgeOddsEntry> Wedges { get; set; } = [];
}
