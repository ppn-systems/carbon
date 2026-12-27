// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Travel;

/// <summary>How a journey that takes time is made (ADR-187 D1).</summary>
public enum JourneyKind : byte
{
    /// <summary>By a waystone the traveller stands at.</summary>
    Waystone = 0,

    /// <summary>By a recall scroll, from anywhere.</summary>
    Recall = 1,

    /// <summary>By a balloon the traveller stands at.</summary>
    Balloon = 2,
}
