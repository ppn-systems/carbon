// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Travel.S2C;

namespace Carbon.Contracts.Maps.Travel;

/// <summary>What a destination of a <see cref="ListWaystonesReply"/> is.</summary>
public enum WaystoneDestinationKind : byte
{
    /// <summary>The traveller's home bed.</summary>
    HomeBed = 0,

    /// <summary>A waystone the traveller built.</summary>
    Waystone = 1,

    /// <summary>The Skyhaven plaza.</summary>
    Skyhaven = 2,
}
