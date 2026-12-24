// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps;

/// <summary>What a destination of a <see cref="S2C.WaystoneList"/> is.</summary>
public enum WaystoneDestinationKind : byte
{
    /// <summary>The traveller's home bed.</summary>
    HomeBed = 0,

    /// <summary>A waystone the traveller built.</summary>
    Waystone = 1,

    /// <summary>The Skyhaven plaza.</summary>
    Skyhaven = 2,
}
