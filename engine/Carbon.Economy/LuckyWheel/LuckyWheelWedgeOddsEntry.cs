// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.LuckyWheel;

/// <summary>JSON shape of one wedge weight entry inside server-only <c>lucky_wheel_odds.json</c> (ADR-082).</summary>
public sealed record LuckyWheelWedgeOddsEntry
{
    /// <summary>Gets or sets the symbolic wedge <c>code</c> matching <c>lucky_wheel.json</c>.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the positive relative roll weight.</summary>
    public int Weight { get; set; }
}
