// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

/// <summary>Limits of waystone travel both sides share (ADR-126).</summary>
public static class WaystoneLimits
{
    /// <summary>Longest waystone name.</summary>
    public const int MaxNameLength = 24;

    /// <summary>Most waystones of their own one list names; the home bed and Skyhaven come on top.</summary>
    public const int MaxListedWaystones = 32;
}
